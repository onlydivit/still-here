using System;
using System.Collections.Generic;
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
    public static partial class HallwayBuilder
    {
        internal const string ScenePath="Assets/Scenes/Hallway_Reference.unity";
        const string Root="Assets/Hallway", Generated=Root+"/Generated", Settings=Root+"/Settings/";
        static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        static StillHereLookProfile look;
        [Serializable] class Placement { public string module; public float[] xyz; public float yaw; }
        [Serializable] class Layout { public Placement[] modules; }
        static T Load<T>(string path) where T:UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidDataException("Missing "+path);
        static GameObject Child(string name,Transform parent=null)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            return go;
        }
        static Color Hex(string code)
        {
            ColorUtility.TryParseHtmlString("#"+code,out var color);
            return color;
        }
        [MenuItem("Still Here/Open Reference Hallway")]
        static void OpenHallway()
        {
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Still Here/Build Reference Hallway")]
        public static void Build()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Generated);
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();
            string lookPath=Settings+"StillHereLookProfile.asset";
            look=AssetDatabase.LoadAssetAtPath<StillHereLookProfile>(lookPath);
            if(!look)
            {
                look=ScriptableObject.CreateInstance<StillHereLookProfile>();
                AssetDatabase.CreateAsset(look,lookPath);
            }
            ConfigurePipeline();
            BuildMaterials();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var environment=Child("Hallway architecture").transform;
            var layouts=JsonUtility.FromJson<Layout>("{\"modules\":"+File.ReadAllText("Tools/Blender/hallway_layout.json")+"}");
            var floor=Instance("PlankFloor",environment);
            float flipZ=Mathf.Sign(floor.GetComponentInChildren<Renderer>().bounds.center.z);
            var side=Instance("SideRoom",environment);
            float flipX=-Mathf.Sign(side.GetComponentInChildren<Renderer>().bounds.center.x);
            UnityEngine.Object.DestroyImmediate(floor);
            UnityEngine.Object.DestroyImmediate(side);
            var conversion=new Vector3(flipX,1,flipZ);
            Debug.Log("Hallway FBX axis correction "+conversion);
            foreach(var item in layouts.modules)
            {
                if(item.module=="Flashlight") continue;
                var pivot=Child(item.module,environment).transform;
                pivot.localPosition=new Vector3(item.xyz[0],item.xyz[2],item.xyz[1]);
                pivot.localRotation=Quaternion.Euler(0,-item.yaw,0);
                pivot.localScale=conversion;
                var instance=Instance(item.module,pivot);
                foreach(var r in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials=r.sharedMaterials.Select(m=>materials[m.name]).ToArray();
                    if(item.module=="Door")
                    {
                        var filter=r.GetComponent<MeshFilter>();
                        filter.sharedMesh=DoorPaintMesh(filter);
                    }
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                    if(!item.module.StartsWith("Curl") && !item.module.StartsWith("Letter") && item.module!="Debris")
                        r.gameObject.AddComponent<MeshCollider>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
                }
            }
            RenderSettings.skybox=null;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Hex("0A0B0C");
            RenderSettings.reflectionIntensity=0;
            RenderSettings.sun=null;
            var probe=Child("Corridor reflection").AddComponent<ReflectionProbe>();
            probe.transform.position=new Vector3(0,1.22f,4.25f);
            probe.size=new Vector3(1.24f,2.44f,10.5f);
            probe.boxProjection=true;
            probe.clearFlags=ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor=Color.black;
            probe.mode=UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;
            probe.resolution=128;
            var probes=Child("Corridor light probes").AddComponent<LightProbeGroup>();
            var points=new List<Vector3>();
            for(int z=-2;z<=19;z++) for(int x=-1;x<=1;x++) foreach(float h in new[]{.35f,1.2f,2.1f}) points.Add(new Vector3(x*.5f,h,z*.5f));
            probes.probePositions=points.ToArray();
            var anchor=Child("Intruder_Anchor").transform;
            anchor.position=new Vector3(-.05f,0,1.45f);
            anchor.rotation=Quaternion.Euler(0,183,0);
            var player=Child("First Person");
            player.transform.position=new Vector3(look.eye.x,.015f,look.eye.z);
            player.transform.rotation=Quaternion.Euler(0,look.yaw,0);
            var camera=Child("First-Person Camera",player.transform).AddComponent<Camera>();
            camera.tag="MainCamera";
            camera.transform.localPosition=Vector3.up*(look.eye.y-.015f);
            camera.transform.localRotation=Quaternion.Euler(look.pitch,0,0);
            camera.fieldOfView=look.fieldOfView;
            camera.nearClipPlane=.03f;
            camera.farClipPlane=30;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;
            camera.allowHDR=true;
            var data=camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            data.antialiasing=AntialiasingMode.TemporalAntiAliasing;
            data.requiresDepthTexture=true;
            var movement=player.AddComponent<HallwayView>();
            movement.hallwayPipeline=Load<UniversalRenderPipelineAsset>(Settings+"PC_RPAsset.asset");
            movement.ApplyPipeline();
            movement.view=camera;
            movement.walker=player.AddComponent<CharacterController>();
            movement.walker.center=Vector3.up*.86f;
            movement.walker.height=1.72f;
            movement.walker.radius=.2f;
            movement.walker.skinWidth=.018f;
            var overlay=camera.gameObject.AddComponent<ReferenceOverlay>();
            overlay.reference=Load<Texture2D>("Assets/Reference/ref_trespasser.png");
            var grade=CreateGrade();
            CreateTorch(camera,conversion,grade);
            CreateDecals();
            AddTrespasser(anchor,camera);
            Physics.SyncTransforms();
            UnityEngine.Object.FindFirstObjectByType<FlashlightRig>().UpdateBounce();
            EditorSceneManager.SaveScene(scene,ScenePath);
            AssetDatabase.SaveAssets();
        }
        static GameObject Instance(string module,Transform parent)
        {
            string location=module=="Flashlight" ? "Assets/Art/Props/" : "Assets/Art/Environment/Hallway/";
            return (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(location+module+".fbx"),parent);
        }
    }
}
