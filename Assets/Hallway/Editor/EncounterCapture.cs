using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using StillHere.Hallway;

namespace StillHere.EditorTools
{
    public static class EncounterCapture
    {
        internal static void Write(Camera camera,TrespasserIdle actor)
        {
            var renderers=actor.GetComponentsInChildren<Renderer>();
            const string output="Verify/phase_5";
            CaptureTools.Capture(camera,output+".png");
            var originalShadows=renderers.Select(r=>r.shadowCastingMode).ToArray();
            var layers=renderers.Select(r=>r.gameObject.layer).ToArray();
            var materials=renderers.Select(r=>r.sharedMaterials).ToArray();
            var data=camera.GetUniversalAdditionalCameraData();
            var post=data.renderPostProcessing;
            var aa=data.antialiasing;
            var culling=camera.cullingMask;
            var white=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            white.SetColor("_BaseColor",Color.white); white.SetFloat("_Cull",0);
            try
            {
                foreach(var r in renderers) r.shadowCastingMode=ShadowCastingMode.Off;
                CaptureTools.Capture(camera,output+"_unshadowed.png");
                foreach(var r in renderers)
                {
                    r.gameObject.layer=30;
                    r.sharedMaterials=Enumerable.Repeat(white,r.sharedMaterials.Length).ToArray();
                }
                camera.cullingMask=1<<30;
                data.renderPostProcessing=false;
                data.antialiasing=AntialiasingMode.None;
                CaptureTools.Capture(camera,output+"_mask.png");
            }
            finally
            {
                for(int i=0;i<renderers.Length;i++)
                {
                    renderers[i].shadowCastingMode=originalShadows[i];
                    renderers[i].gameObject.layer=layers[i]; renderers[i].sharedMaterials=materials[i];
                }
                camera.cullingMask=culling; data.renderPostProcessing=post; data.antialiasing=aa;
                UnityEngine.Object.DestroyImmediate(white);
            }
            var hand=actor.animator.GetBoneTransform(HumanBodyBones.RightHand);
            var convergence=camera.WorldToViewportPoint(camera.transform.position+Vector3.forward*10000);
            var props=renderers.SelectMany(r=>r.sharedMaterials).Distinct().ToArray();
            var report=new[]{
                "Humanoid "+actor.animator.isHuman+", valid "+actor.animator.avatar.isValid,
                "Mesh renderers "+renderers.Length+", materials "+string.Join(", ",props.Select(m=>m.name)),
                "All materials resolve "+props.All(m=>m && m.GetTexture("_BaseMap") && m.GetTexture("_BumpMap") && m.GetTexture("_MetallicGlossMap") && m.GetTexture("_OcclusionMap")),
                "Casts shadow "+renderers.All(r=>r.shadowCastingMode!=ShadowCastingMode.Off),
                "Grip under RightHand "+actor.crowbarGrip.IsChildOf(hand)+", grip world "+actor.crowbarGrip.position,
                "Eye pivots "+actor.eyes.Length+", head world "+actor.head.position+", neck "+actor.neck.position,
                "Projected corridor axis at 512x288 "+(convergence.x*512).ToString("F1")+", "+((1-convergence.y)*288).ToString("F1"),
                "Animation "+(actor.animator.runtimeAnimatorController?"FBX idle":"procedural idle")
            };
            File.WriteAllLines(output+"_scene.txt",report);
            Debug.Log(string.Join("\n",report));
        }
    }
}
