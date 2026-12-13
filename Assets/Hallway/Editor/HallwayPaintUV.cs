using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StillHere.EditorTools
{
    public static partial class HallwayBuilder
    {
        // The door FBX uses a unique prop unwrap. Give its paint a metre-scale UV set
        // for this tiled material, keeping the FBX and its lightmap coordinates intact.
        static Mesh DoorPaintMesh(MeshFilter filter)
        {
            string path=Generated+"/TiledDoor.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved) return saved;
            var input=filter.sharedMesh;
            var p=input.vertices; var n=input.normals; var lightmap=input.uv2;
            var vertices=new List<Vector3>(); var normals=new List<Vector3>();
            var baseUV=new List<Vector2>(); var bakedUV=new List<Vector2>();
            var triangles=new List<int[]>();
            var scale=filter.transform.lossyScale;
            scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
            for(int s=0;s<input.subMeshCount;s++)
            {
                var indices=input.GetTriangles(s);
                var expanded=new int[indices.Length];
                for(int t=0;t<indices.Length;t+=3)
                {
                    var face=Vector3.Cross(p[indices[t+1]]-p[indices[t]],p[indices[t+2]]-p[indices[t]]);
                    int axis=Mathf.Abs(face.x)>Mathf.Abs(face.z) ? 0 : 2;
                    if(Mathf.Abs(face.y)>Mathf.Abs(face[axis])) axis=1;
                    for(int j=t;j<t+3;j++)
                    {
                        int i=indices[j];
                        var metres=Vector3.Scale(p[i],scale);
                        expanded[j]=vertices.Count;
                        vertices.Add(p[i]); normals.Add(n[i]);
                        baseUV.Add(axis==1 ? new Vector2(metres.x,metres.z) : new Vector2(axis==0 ? metres.z : metres.x,metres.y));
                        bakedUV.Add(lightmap.Length==p.Length ? lightmap[i] : Vector2.zero);
                    }
                }
                triangles.Add(expanded);
            }
            var mesh=new Mesh {name="Door with tiled paint coordinates"};
            mesh.SetVertices(vertices); mesh.SetNormals(normals);
            mesh.SetUVs(0,baseUV); mesh.SetUVs(1,bakedUV);
            mesh.subMeshCount=triangles.Count;
            for(int i=0;i<triangles.Count;i++) mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }
    }
}
