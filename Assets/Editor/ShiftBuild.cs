using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class ShiftBuild
{
    public const string ScenePath="Assets/Scenes/NightShift.unity";
    const string NavPath="Assets/Scenes/HouseNavigation.asset";
    [MenuItem("Still Here/Open night shift")]
    public static void OpenShift()
    {
        if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
    }
    [MenuItem("Still Here/Bake and validate house")]
    public static void ValidateHouse()
    {
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var shift=UnityEngine.Object.FindAnyObjectByType<Shift>();
        if(!shift || !shift.stranger || !shift.doorHinge || shift.stations.Any(s=>!s))
            throw new InvalidOperationException("Incomplete scene references");
        if(shift.stations.Count(s=>s.kind==Station.Kind.Key)!=4 ||
           shift.stations.Count(s=>s.kind==Station.Kind.Chore)!=4 ||
           shift.stations.Count(s=>s.kind==Station.Kind.Exit)!=1) throw new InvalidOperationException("Incorrect objectives");
        Physics.SyncTransforms();
        var data=Resident.Bake(shift.architecture);
        if(!data) throw new InvalidOperationException("Cannot bake the house");
        var nav=NavMesh.AddNavMeshData(data);
        try
        {
            foreach(var room in shift.stranger.rooms)
            {
                var path=new NavMeshPath();
                if(!NavMesh.CalculatePath(shift.transform.position,room.position,NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete)
                    throw new InvalidOperationException("Unreachable room: "+room.name);
            }
        }
        finally{nav.Remove();}
        var existing=AssetDatabase.LoadAssetAtPath<NavMeshData>(NavPath);
        if(existing) {EditorUtility.CopySerialized(data,existing);UnityEngine.Object.DestroyImmediate(data);data=existing;}
        else AssetDatabase.CreateAsset(data,NavPath);
        shift.stranger.bakedHouse=data;
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Debug.Log("House validation passed. Nine rooms and nine interactions.");
    }
    [MenuItem("Still Here/Build Windows x64")]
    public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Windows/StillHere.exe");

    [MenuItem("Still Here/Build Android APK")]
    public static void Android() => Build(BuildTarget.Android, "Android/StillHere.apk");

    [MenuItem("Still Here/Export iOS Xcode project")]
    public static void IOS() => Build(BuildTarget.iOS, "iOS");

    static void Build(BuildTarget target, string output)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target),target))
            throw new InvalidOperationException("Install Unity build support for " + target + " in Unity Hub.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/StillHere.png");
        if (!icon) throw new InvalidOperationException("Still Here title artwork missing.");
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,new[]{icon});
        ValidateHouse();
        string path=Path.GetFullPath(Path.Combine("Builds",output));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        bool bundle=EditorUserBuildSettings.buildAppBundle;
        try
        {
            if(target==BuildTarget.Android) EditorUserBuildSettings.buildAppBundle=false;
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{ScenePath},locationPathName=path,
                target=target,options=BuildOptions.None });
            if(report.summary.result!=BuildResult.Succeeded)
                throw new Exception(target+" build failed with "+report.summary.totalErrors+" errors.");
        }
        finally
        {
            if(target==BuildTarget.Android) EditorUserBuildSettings.buildAppBundle=bundle;
        }
    }
}
