using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using StillHere.Hallway;

namespace StillHere.EditorTools
{
    public static partial class HallwayBuilder
    {
        static Texture2D Cookie()
        {
            string path=Generated+"/TungstenCookie.asset";
            var image=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(image) return image;
            const int size=512;
            image=new Texture2D(size,size,TextureFormat.R8,false,true);
            image.wrapMode=TextureWrapMode.Clamp;
            image.filterMode=FilterMode.Bilinear;
            var pixels=new byte[size*size];
            for(int y=0;y<size;y++) for(int x=0;x<size;x++)
            {
                Vector2 p=new Vector2((x+.5f)/size*2-1,(y+.5f)/size*2-1);
                float r=p.magnitude;
                float rings=.045f*Mathf.Exp(-Mathf.Pow((r-.35f)/.022f,2))+.035f*Mathf.Exp(-Mathf.Pow((r-.7f)/.028f,2));
                float smudge=.1f*Mathf.Exp(-22*(p-new Vector2(.24f,-.16f)).sqrMagnitude);
                float value=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1,r)))*(.88f+.12f*Mathf.Exp(-8*r*r)+rings-smudge);
                pixels[y*size+x]=(byte)(255*Mathf.Clamp01(value));
            }
            image.SetPixelData(pixels,0);
            image.Apply();
            AssetDatabase.CreateAsset(image,path);
            return image;
        }
        static Mesh BeamMesh()
        {
            string path=Generated+"/FlashlightCone.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh) return mesh;
            const int sides=48;
            var vertices=new Vector3[sides*2];
            var triangles=new int[sides*6];
            for(int i=0;i<sides;i++)
            {
                float a=i*2*Mathf.PI/sides;
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                vertices[2*i]=radial*.019f;
                vertices[2*i+1]=radial*(.019f+3*Mathf.Tan(29*Mathf.Deg2Rad))+Vector3.forward*3;
                int j=(i+1)%sides;
                int offset=6*i;
                triangles[offset]=i*2; triangles[offset+1]=j*2; triangles[offset+2]=i*2+1;
                triangles[offset+3]=j*2; triangles[offset+4]=j*2+1; triangles[offset+5]=i*2+1;
            }
            mesh=new Mesh {name="Three metre flashlight scatter",vertices=vertices,triangles=triangles};
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }
        static void CreateTorch(Camera camera,Vector3 conversion,Volume grade)
        {
            var rig=Child("FlashlightRig",camera.transform).AddComponent<FlashlightRig>();
            rig.view=camera; rig.grade=grade;
            rig.transform.localPosition=look.lensOffset;
            Vector3 aim=new Vector3(look.beamAimOffset.x,look.beamAimOffset.y,look.convergenceDistance);
            rig.transform.localRotation=Quaternion.LookRotation(aim-rig.transform.localPosition);
            var basis=Child("FBX axes",rig.transform).transform;
            basis.localScale=conversion;
            var shell=Instance("Flashlight",basis);
            foreach(var r in shell.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials=r.sharedMaterials.Select(m=>materials[m.name]).ToArray();
                r.shadowCastingMode=ShadowCastingMode.Off;
            }
            var torch=Child("Tungsten spot",rig.transform).AddComponent<Light>();
            rig.spot=torch;
            torch.transform.localPosition=Vector3.forward*.016f;
            torch.type=LightType.Spot; torch.range=look.range; torch.spotAngle=look.outerAngle;
            torch.innerSpotAngle=Mathf.Min(look.innerAngle,look.outerAngle);
            torch.intensity=look.spotIntensity; torch.useColorTemperature=true; torch.colorTemperature=look.kelvin;
            torch.shadows=LightShadows.Soft; torch.shadowResolution=LightShadowResolution.High;
            torch.shadowBias=.02f; torch.shadowNormalBias=.25f; torch.shadowNearPlane=.1f;
            torch.GetUniversalAdditionalLightData().usePipelineSettings=false;
            torch.cookie=Cookie();
            var bounce=Child("Flashlight bounce",rig.transform).AddComponent<Light>();
            rig.bounce=bounce;
            bounce.type=LightType.Point; bounce.range=look.bounceRange; bounce.intensity=look.bounceIntensity; bounce.color=look.bounceColor;
            bounce.shadows=LightShadows.None;
            var beam=Child("Suspended haze",rig.transform);
            beam.AddComponent<MeshFilter>().sharedMesh=BeamMesh();
            var beamRenderer=beam.AddComponent<MeshRenderer>();
            beamRenderer.shadowCastingMode=ShadowCastingMode.Off;
            beamRenderer.receiveShadows=false;
            beamRenderer.sharedMaterial=MaterialAsset("Lens scatter",Load<Shader>(Root+"/TorchScatter.shadergraph"));
            var dust=Child("Dust in beam",camera.transform).AddComponent<ParticleSystem>();
            dust.transform.localPosition=Vector3.forward*2.6f;
            var main=dust.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=250; main.prewarm=true; main.startSpeed=new ParticleSystem.MinMaxCurve(.01f,.03f);
            main.startSize=new ParticleSystem.MinMaxCurve(.0015f,.005f); main.startLifetime=12;
            main.startColor=new Color(.65f,.6f,.53f,.37f);
            var emission=dust.emission; emission.rateOverTime=20;
            var shape=dust.shape; shape.shapeType=ParticleSystemShapeType.Box; shape.scale=new Vector3(3,2.4f,5);
            var noise=dust.noise; noise.enabled=true; noise.strength=.009f; noise.frequency=.4f;
            var dustMaterial=MaterialAsset("Lit dust",Shader.Find("Universal Render Pipeline/Particles/Lit"));
            dustMaterial.SetFloat("_Surface",1); dustMaterial.SetFloat("_Blend",0);
            dustMaterial.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha); dustMaterial.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            dustMaterial.SetFloat("_ZWrite",0); dustMaterial.renderQueue=(int)RenderQueue.Transparent;
            dustMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dustMaterial.SetFloat("_Smoothness",0);
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=dustMaterial;
        }
    }
}
