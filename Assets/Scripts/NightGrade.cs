using UnityEngine;
[RequireComponent(typeof(Camera))]
public sealed class NightGrade : MonoBehaviour
{
    Material grade;
    void Start()
    {
        var shader=Resources.Load<Shader>("NightGrade");
        if(shader && shader.isSupported) grade=new Material(shader);
    }
    void OnRenderImage(RenderTexture src,RenderTexture dst)
    { if(grade) Graphics.Blit(src,dst,grade); else Graphics.Blit(src,dst); }
    void OnDestroy(){if(grade) Destroy(grade);}
}
