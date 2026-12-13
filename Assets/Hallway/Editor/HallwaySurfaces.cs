using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StillHere.EditorTools
{
    public static partial class HallwayBuilder
    {
        static void SetInt(SerializedObject obj,string name,int value) => obj.FindProperty(name).intValue=value;
        static void ConfigurePipeline()
        {
            var pipeline=Load<UniversalRenderPipelineAsset>(Settings+"PC_RPAsset.asset");
            var p=new SerializedObject(pipeline);
            SetInt(p,"m_AdditionalLightsCookieFormat",(int)LightCookieFormat.GrayscaleHigh);
            SetInt(p,"m_AdditionalLightsShadowmapResolution",4096);
            SetInt(p,"m_AdditionalLightsShadowResolutionTierLow",512);
            SetInt(p,"m_AdditionalLightsShadowResolutionTierMedium",1024);
            SetInt(p,"m_AdditionalLightsShadowResolutionTierHigh",2048);
            p.ApplyModifiedPropertiesWithoutUndo();
            var renderer=Load<UniversalRendererData>(Settings+"PC_Renderer.asset");
            var ao=renderer.rendererFeatures.First(f=>f.name=="ScreenSpaceAmbientOcclusion");
            var settings=new SerializedObject(ao);
            var ambient=settings.FindProperty("m_Settings");
            ambient.FindPropertyRelative("Intensity").floatValue=.9f;
            ambient.FindPropertyRelative("Radius").floatValue=.25f;
            ambient.FindPropertyRelative("DirectLightingStrength").floatValue=.3f;
            ambient.FindPropertyRelative("Samples").intValue=0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            if(!renderer.rendererFeatures.Any(f=>f is DecalRendererFeature))
            {
                var decal=ScriptableObject.CreateInstance<DecalRendererFeature>();
                decal.name="Hallway Decals";
                AssetDatabase.AddObjectToAsset(decal,renderer);
                renderer.rendererFeatures.Add(decal);
                decal.Create();
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssets();
            }
        }
        static Texture2D Texture(string variant,string role)
        {
            string path=Root+"/Surfaces/"+variant+"_"+role+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            bool normal=role=="Normal",srgb=role=="Base" || role=="Decal";
            var type=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if(importer.textureType!=type || importer.sRGBTexture!=srgb || importer.alphaIsTransparency!=(role=="Decal"))
            {
                importer.textureType=type;
                importer.sRGBTexture=srgb;
                importer.alphaIsTransparency=role=="Decal";
                importer.SaveAndReimport();
            }
            return Load<Texture2D>(path);
        }
        static Material MaterialAsset(string name,Shader shader)
        {
            if(!shader) throw new InvalidOperationException("Missing shader for "+name);
            string path=Generated+"/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat) { mat=new Material(shader); AssetDatabase.CreateAsset(mat,path); }
            else mat.shader=shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }
        static void BuildMaterials()
        {
            materials.Clear();
            var variants=new Dictionary<string,string> {
                {"Wallpaper","Floral"},{"PaperBacking","Backing"},{"Plaster","Plaster"},{"Wainscot","Walnut"},
                {"PaintedTrim","OldPaint"},{"Door","OldPaint"},{"Floor","Floor"},{"Metal_DarkBronze","Bronze"},
                {"Props_Wood","Walnut"},{"Paper","Paper"},{"Flashlight","Torch"},{"FlashlightLens","Bronze"} };
            foreach(var entry in variants)
            {
                string key="M_"+entry.Key;
                var mat=MaterialAsset(key,Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap",Texture(entry.Value,"Base"));
                mat.SetTexture("_BumpMap",Texture(entry.Value,"Normal"));
                var mask=Texture(entry.Value,"Mask");
                mat.SetTexture("_MetallicGlossMap",mask);
                mat.SetTexture("_OcclusionMap",mask);
                mat.SetFloat("_Smoothness",1);
                if(entry.Value=="OldPaint")
                {
                    mat.SetColor("_BaseColor",look.trimTint);
                    mat.SetTextureScale("_BaseMap",look.paintTiling);
                    mat.SetFloat("_BumpScale",.24f);
                }
                if(entry.Key=="Wainscot")
                {
                    // Pick up low-angle bounce along the grooves without polishing the entire panel.
                    mat.SetColor("_BaseColor",look.panelTint);
                    mat.SetFloat("_BumpScale",.65f);
                }
                if(entry.Value=="Plaster") mat.SetFloat("_BumpScale",.38f);
                if(entry.Value=="Floral") mat.SetTextureScale("_BaseMap",Vector2.one*1.85f);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
                if(entry.Key=="Wallpaper" || entry.Key=="PaperBacking" || entry.Key=="Paper") mat.SetFloat("_Cull",0);
                if(entry.Key=="FlashlightLens")
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor",Hex("FFF1DC").linear*6);
                }
                materials.Add(key,mat);
            }
        }
        static Volume CreateGrade()
        {
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Generated+"/PP_HorrorGrade.asset");
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile,Generated+"/PP_HorrorGrade.asset");
            }
            T Override<T>() where T:VolumeComponent
            {
                if(!profile.TryGet<T>(out var effect))
                {
                    effect=profile.Add<T>();
                    AssetDatabase.AddObjectToAsset(effect,profile);
                }
                EditorUtility.SetDirty(effect);
                return effect;
            }
            Override<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color=Override<ColorAdjustments>();
            color.postExposure.Override(look.exposure);
            color.contrast.Override(look.contrast);
            color.saturation.Override(look.saturation);
            color.colorFilter.Override(look.colorFilter);
            var wheels=Override<LiftGammaGain>();
            wheels.lift.Override(new Vector4(1,1-look.shadowGreenReduction,1-look.shadowBlueReduction,look.shadowLift));
            wheels.gamma.Override(new Vector4(1,1,1,look.middleGamma));
            var split=Override<SplitToning>();
            split.shadows.Override(look.shadows);
            split.highlights.Override(look.highlights);
            split.balance.Override(look.splitBalance);
            var bloom=Override<Bloom>();
            bloom.threshold.Override(look.bloomThreshold);
            bloom.intensity.Override(look.bloom);
            bloom.scatter.Override(look.bloomScatter);
            var vignette=Override<Vignette>();
            vignette.intensity.Override(look.vignette); vignette.smoothness.Override(look.vignetteSmoothness);
            var grain=Override<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium2); grain.intensity.Override(look.filmGrain); grain.response.Override(.8f);
            Override<ChromaticAberration>().intensity.Override(look.aberration);
            var focus=Override<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Bokeh); focus.focusDistance.Override(1.45f);
            focus.focalLength.Override(35); focus.aperture.Override(2.8f);
            Override<MotionBlur>().intensity.Override(0);
            EditorUtility.SetDirty(profile);
            var volume=Child("PP_HorrorGrade").AddComponent<Volume>();
            volume.isGlobal=true; volume.priority=10; volume.sharedProfile=profile;
            return volume;
        }
        static void CreateDecals()
        {
            var root=Child("Surface wear").transform;
            var shader=Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Decal.shadergraph");
            void Project(string kind,Vector3 position,Vector3 forward,Vector2 area)
            {
                var material=MaterialAsset(kind,shader);
                material.SetTexture("Base_Map",Texture(kind,"Decal"));
                var decal=Child(kind,root).AddComponent<DecalProjector>();
                decal.transform.SetPositionAndRotation(position,Quaternion.LookRotation(forward,Mathf.Abs(forward.y)>.9f ? Vector3.forward : Vector3.up));
                decal.size=new Vector3(area.x,area.y,.12f);
                decal.material=material;
            }
            for(int i=0;i<7;i++)
            {
                float side=i%2==0 ? 1 : -1;
                float z=1.9f+i*.98f;
                Project("Damp",new Vector3(side*.61f,.30f,z),Vector3.right*side,new Vector2(.73f,.46f));
                if(i%3==0) Project("Damp",new Vector3(side*.61f,2.02f,z),Vector3.right*side,new Vector2(.38f,.82f));
            }
            Project("Scuff",new Vector3(.08f,.02f,2),Vector3.down,new Vector2(.4f,1.2f));
            Project("Scrap",new Vector3(-.32f,.015f,2.5f),Vector3.down,new Vector2(.16f,.23f));
        }
    }
}
