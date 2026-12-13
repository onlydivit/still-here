using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using StillHere.Hallway;

namespace StillHere.EditorTools
{
    public static class CaptureTools
    {
        public static void BuildAndCapture()
        {
            HallwayBuilder.Build();
            CaptureReferenceStill();
        }
        public static void CaptureReferenceStill()
        {
            if(EditorSceneManager.GetActiveScene().path!=HallwayBuilder.ScenePath)
                EditorSceneManager.OpenScene(HallwayBuilder.ScenePath);
            Directory.CreateDirectory("Verify");
            var view=UnityEngine.Object.FindFirstObjectByType<HallwayView>();
            view.ApplyPipeline();
            var camera=view.view;
            var torch=UnityEngine.Object.FindFirstObjectByType<FlashlightRig>();
            Physics.SyncTransforms();
            torch.UpdateBounce();
            UnityEngine.Object.FindFirstObjectByType<ParticleSystem>().Simulate(8,true,true,true);
            var actor=UnityEngine.Object.FindFirstObjectByType<TrespasserIdle>();
            if(actor)
            {
                EncounterCapture.Write(camera,actor);
                return;
            }
            Capture(camera,"Verify/phase_2.png");
            var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var filters=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            var overlay=camera.GetComponent<ReferenceOverlay>();
            bool initial=overlay.visible;
            float opacity=overlay.opacity;
            void Send(KeyCode key) => overlay.HandleKey(new Event {type=EventType.KeyDown,keyCode=key});
            Send(KeyCode.F1); Send(KeyCode.RightBracket);
            bool overlayResponds=overlay.visible!=initial && Mathf.Approximately(overlay.opacity,opacity+.05f);
            Send(KeyCode.LeftBracket); Send(KeyCode.F1);
            overlayResponds &= overlay.visible==initial && Mathf.Approximately(overlay.opacity,opacity);
            var audit=new string[] {
                "Pipeline "+GraphicsSettings.currentRenderPipeline?.name+" / "+RenderPipelineManager.currentPipeline?.GetType().Name,
                "Color space "+QualitySettings.activeColorSpace+", AA "+camera.GetUniversalAdditionalCameraData().antialiasing,
                "Lights "+string.Join(", ",lights.Select(l=>l.name+" "+l.type+" "+l.intensity)),
                "Cookie "+torch.spot.cookie.width+"x"+torch.spot.cookie.height+" "+((Texture2D)torch.spot.cookie).format,
                "Mesh filters "+filters.Length+", built-in primitive meshes "+filters.Count(f=>AssetDatabase.GetAssetPath(f.sharedMesh)=="Library/unity default resources"),
                "Decals "+UnityEngine.Object.FindObjectsByType<DecalProjector>(FindObjectsSortMode.None).Length,
                "Probe samples "+UnityEngine.Object.FindFirstObjectByType<LightProbeGroup>().probePositions.Length,
                "Overlay "+overlay.reference.name+" opacity "+overlay.opacity+", F1 and bracket event check "+overlayResponds,
                "Bounce position "+torch.bounce.transform.position
            };
            File.WriteAllLines("Verify/phase_2_scene.txt",audit);
            Debug.Log(string.Join("\n",audit));
        }
        [MenuItem("Still Here/Capture 1920x1080 Still")]
        static void MenuCapture()
        {
            var camera=Camera.main;
            if(!camera) throw new InvalidOperationException("Open the reference hallway to capture the first-person camera.");
            Directory.CreateDirectory("Screenshots");
            string path="Screenshots/Hallway_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".png";
            Capture(camera,path);
            Debug.Log("Saved "+Path.GetFullPath(path));
        }
        internal static void Capture(Camera camera,string path)
        {
            var previousActive=RenderTexture.active;
            var previousTarget=camera.targetTexture;
            var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;
                for(int frame=0;frame<4;frame++) camera.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1920,1080),0,0);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previousActive;
                camera.targetTexture=previousTarget;
                UnityEngine.Object.DestroyImmediate(image);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
