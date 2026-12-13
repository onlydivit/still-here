using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using StillHere.Hallway;

namespace StillHere.EditorTools
{
    public static partial class HallwayBuilder
    {
        const string CharacterFolder="Assets/Art/Characters/Trespasser/";
        const string ActorPath=CharacterFolder+"Trespasser.fbx";
        static void ConfigureActorImport()
        {
            var model=(ModelImporter)AssetImporter.GetAtPath(ActorPath);
            if(model.animationType==ModelImporterAnimationType.Human && model.avatarSetup==ModelImporterAvatarSetup.CreateFromThisModel &&
                model.globalScale==1 && model.importBlendShapes && model.importTangents==ModelImporterTangents.CalculateMikk && !model.optimizeGameObjects) return;
            model.animationType=ModelImporterAnimationType.Human;
            model.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            model.globalScale=1; model.importBlendShapes=true; model.importTangents=ModelImporterTangents.CalculateMikk;
            model.optimizeGameObjects=false;
            model.SaveAndReimport();
        }
        static Texture2D ActorTexture(string path,string role)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            bool normal=role=="Normal",color=role=="BaseColor";
            var type=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if(importer.textureType!=type || importer.sRGBTexture!=color)
            {
                importer.textureType=type; importer.sRGBTexture=color;
                importer.SaveAndReimport();
            }
            return Load<Texture2D>(path);
        }
        static Material ActorMaterial(string kind)
        {
            bool mask=kind=="Mask";
            var mat=MaterialAsset("Trespasser_"+kind,Shader.Find("Universal Render Pipeline/"+(mask?"Complex Lit":"Lit")));
            string prefix=kind=="Crowbar" ? "Assets/Art/Props/Crowbar_" : CharacterFolder+"Textures/"+kind+"_";
            mat.SetTexture("_BaseMap",ActorTexture(prefix+"BaseColor.png","BaseColor"));
            mat.SetTexture("_BumpMap",ActorTexture(prefix+"Normal.png","Normal"));
            var packed=ActorTexture(prefix+"Mask.png","Mask");
            mat.SetTexture("_OcclusionMap",packed); mat.SetTexture("_MetallicGlossMap",packed);
            mat.EnableKeyword("_NORMALMAP"); mat.EnableKeyword("_OCCLUSIONMAP"); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            // Alpha already contains the baked eye smoothness of 0.95.
            mat.SetFloat("_Smoothness",1);
            if(kind=="Coat")
            {
                mat.SetFloat("_Smoothness",.82f);
                mat.SetFloat("_BumpScale",.62f);
                mat.SetColor("_BaseColor",new Color(.83f,.86f,.90f,1));
                mat.SetFloat("_SpecularHighlights",0);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            if(kind=="Shirt") mat.SetColor("_BaseColor",new Color(.74f,.73f,.68f,1));
            if(kind=="Mask") mat.SetColor("_BaseColor",new Color(.85f,.84f,.82f,1));
            if(kind=="Skin") mat.SetColor("_BaseColor",new Color(.83f,.76f,.72f,1));
            if(kind=="Hood") mat.SetColor("_BaseColor",new Color(.76f,.77f,.74f,1));
            if(mask)
            {
                mat.SetFloat("_ClearCoat",1); mat.SetFloat("_ClearCoatMask",.3f); mat.SetFloat("_ClearCoatSmoothness",.65f);
                mat.EnableKeyword("_CLEARCOAT");
            }
            if(kind=="Hair" || kind=="Hood" || kind=="Coat" || kind=="Shirt") mat.SetFloat("_Cull",0);
            return mat;
        }
        static void AddTrespasser(Transform anchor,Camera camera)
        {
            ConfigureActorImport();
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(ActorPath),anchor);
            var animator=actor.GetComponentInChildren<Animator>();
            if(!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman)
                throw new InvalidOperationException("The Trespasser requires a valid Humanoid avatar.");
            Transform Bone(HumanBodyBones id)=>animator.GetBoneTransform(id);
            var shoulderAxis=Bone(HumanBodyBones.RightUpperArm).position-Bone(HumanBodyBones.LeftUpperArm).position;
            Vector3 front=Vector3.Cross(shoulderAxis,Vector3.up);
            actor.transform.RotateAround(actor.transform.position,Vector3.up,Vector3.SignedAngle(front,anchor.forward,Vector3.up));
            var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            float minY=float.PositiveInfinity,maxY=float.NegativeInfinity;
            var library=new Dictionary<string,Material>();
            foreach(var skin in skins)
            {
                var baked=new Mesh();
                skin.BakeMesh(baked,false);
                foreach(var vertex in baked.vertices)
                {
                    float y=skin.transform.TransformPoint(vertex).y;
                    minY=Mathf.Min(minY,y); maxY=Mathf.Max(maxY,y);
                }
                UnityEngine.Object.DestroyImmediate(baked);
                var assigned=skin.sharedMaterials;
                for(int i=0;i<assigned.Length;i++)
                {
                    string name=assigned[i].name.Replace("Trespasser_","");
                    if(!library.TryGetValue(name,out var mat)) library[name]=mat=ActorMaterial(name);
                    assigned[i]=mat;
                }
                skin.sharedMaterials=assigned;
                skin.shadowCastingMode=ShadowCastingMode.TwoSided;
                skin.updateWhenOffscreen=true;
            }
            float height=maxY-minY;
            Debug.Log("Trespasser imported rest mesh height "+height+" m");
            if(height<1.75f || height>1.85f) Debug.LogWarning("Trespasser height is outside the requested tolerance.");
            var idle=actor.AddComponent<TrespasserIdle>();
            idle.animator=animator; idle.facing=anchor; idle.gazeTarget=camera.transform;
            idle.chest=Bone(HumanBodyBones.Chest); idle.neck=Bone(HumanBodyBones.Neck); idle.head=Bone(HumanBodyBones.Head);
            idle.eyes=BindEyes(skins.First(r=>r.name=="Eyes"),idle.head,anchor);
            var clipPath=CharacterFolder+"Anim/Idle.fbx";
            if(System.IO.File.Exists(clipPath))
            {
                var source=(ModelImporter)AssetImporter.GetAtPath(clipPath);
                if(source.animationType!=ModelImporterAnimationType.Human)
                {
                    source.animationType=ModelImporterAnimationType.Human; source.SaveAndReimport();
                }
                var clip=AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
                var controllerPath=Generated+"/TrespasserIdle.controller";
                var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) ?? AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var states=controller.layers[0].stateMachine;
                var state=states.defaultState ? states.defaultState : states.AddState("Idle");
                state.motion=clip; states.defaultState=state;
                animator.runtimeAnimatorController=controller;
                animator.applyRootMotion=false;
            }
            else animator.enabled=false;
            var hips=Bone(HumanBodyBones.Hips);
            hips.rotation=Quaternion.AngleAxis(2,anchor.forward)*hips.rotation;
            idle.chest.rotation=Quaternion.AngleAxis(6,anchor.right)*Quaternion.AngleAxis(2,anchor.forward)*idle.chest.rotation;
            foreach(bool left in new[]{true,false})
            {
                float sign=left?-1:1;
                var shoulder=Bone(left?HumanBodyBones.LeftShoulder:HumanBodyBones.RightShoulder);
                if(shoulder) shoulder.rotation=Quaternion.AngleAxis(-sign*(left?4:6),anchor.forward)*shoulder.rotation;
                var upper=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                var fore=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                var hand=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                void Aim(Transform joint,Transform end, Vector3 dir)
                {
                    joint.rotation=Quaternion.FromToRotation(end.position-joint.position,dir)*joint.rotation;
                }
                Aim(upper,fore,Vector3.down+anchor.right*sign*(left?.22f:.29f)-anchor.forward*.04f);
                Aim(fore,hand,Vector3.down+anchor.forward*(left?.18f:.48f)+anchor.right*sign*(left?.14f:.26f));
                var finger=Bone(left?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal);
                if(finger) Aim(hand,finger,Vector3.down+anchor.forward*.10f);
                if(!left)
                {
                    foreach(var id in new[]{HumanBodyBones.RightIndexProximal,HumanBodyBones.RightMiddleProximal,
                        HumanBodyBones.RightRingProximal,HumanBodyBones.RightLittleProximal})
                    {
                        var proximal=Bone(id);
                        if(!proximal || proximal.childCount==0) continue;
                        var middle=proximal.GetChild(0);
                        Vector3 curlAxis=Vector3.Cross(middle.position-proximal.position,-anchor.right).normalized;
                        proximal.Rotate(curlAxis,40,Space.World);
                        middle.Rotate(curlAxis,62,Space.World);
                        if(middle.childCount>0) middle.GetChild(0).Rotate(curlAxis,31,Space.World);
                    }
                }
            }
            var socket=actor.GetComponentsInChildren<Transform>().First(t=>t.name=="Socket_RightHand_Crowbar");
            var grip=Child("Crowbar grip",socket).transform;
            var knuckle=Bone(HumanBodyBones.RightMiddleProximal);
            if(knuckle) grip.position=knuckle.position-anchor.right*.022f-Vector3.up*.018f;
            idle.crowbarGrip=grip;
            var bar=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Art/Props/Crowbar.fbx"));
            Vector3 direction=(Vector3.down+anchor.right*.65f+anchor.forward*.12f).normalized;
            bar.transform.rotation=Quaternion.FromToRotation(Vector3.up,direction)*bar.transform.rotation;
            bar.transform.position=grip.position+direction*.60f;
            bar.transform.SetParent(grip,true);
            foreach(var r in bar.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=ActorMaterial("Crowbar");
            idle.BindRest();
            idle.Pose(0);
            foreach(var part in actor.GetComponentsInChildren<Component>())
                if(part && PrefabUtility.IsPartOfPrefabInstance(part))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            var collider=anchor.gameObject.AddComponent<CapsuleCollider>();
            collider.center=new Vector3(0,.9f,0); collider.height=1.75f; collider.radius=.19f;
        }
        static Transform[] BindEyes(SkinnedMeshRenderer skin,Transform head,Transform facing)
        {
            var mesh=new Mesh(); skin.BakeMesh(mesh,false);
            var verts=mesh.vertices.Select(v=>skin.transform.TransformPoint(v)).ToArray();
            float middle=verts.Average(v=>Vector3.Dot(v,facing.right));
            var halves=verts.Select(v=>Vector3.Dot(v,facing.right)<middle?0:1).ToArray();
            var eyes=new Transform[2];
            for(int i=0;i<2;i++)
            {
                var points=verts.Where((v,k)=>halves[k]==i).ToArray();
                var pivot=Child(i==0?"Left eye socket":"Right eye socket",head).transform;
                pivot.position=points.Aggregate(Vector3.zero,(a,b)=>a+b)/points.Length;
                pivot.rotation=facing.rotation;
                eyes[i]=Child("Gaze",pivot).transform;
            }
            mesh.boneWeights=halves.Select(side=>new BoneWeight {boneIndex0=side,weight0=1}).ToArray();
            mesh.bindposes=eyes.Select(e=>e.worldToLocalMatrix*skin.transform.localToWorldMatrix).ToArray();
            string path=Generated+"/TrespasserGaze.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved) { EditorUtility.CopySerialized(mesh,saved); UnityEngine.Object.DestroyImmediate(mesh); }
            else { AssetDatabase.CreateAsset(mesh,path); saved=mesh; }
            skin.sharedMesh=saved; skin.bones=eyes; skin.rootBone=head;
            return eyes;
        }
    }
}
