using UnityEngine;

namespace StillHere.Hallway
{
    [CreateAssetMenu(menuName="Still Here/Hallway look profile")]
    public sealed class StillHereLookProfile : ScriptableObject
    {
        [Header("First-person framing")]
        public Vector3 eye = new Vector3(-.072f,1.155f,.02f);
        [Range(-30,30)] public float pitch = -2.9f;
        [Range(-30,30)] public float yaw = 1.3f;
        [Range(35,90)] public float fieldOfView = 49;
        public Vector3 lensOffset = new Vector3(-.274f,-.089f,.46f);
        [Min(.2f)] public float convergenceDistance = 2;
        public Vector2 beamAimOffset = new Vector2(.2f,.39f);

        [Header("Flashlight")]
        [Range(1000,10000)] public float kelvin = 5000;
        [Min(0)] public float spotIntensity = 4.72f;
        [Min(.1f)] public float range = 15;
        [Range(1,120)] public float outerAngle = 82;
        [Range(0,100)] public float innerAngle = 34;
        [Min(0)] public float bounceIntensity = 1.52f;
        [Min(.1f)] public float bounceRange = 6.5f;
        public Color bounceColor = new Color(.75f,.83f,.92f,1);

        [Header("Woodwork")]
        [ColorUsage(false,true)] public Color panelTint = new Color(1.55f,1.46f,1.35f,1);
        public Color trimTint = new Color(.7f,.66f,.6f,1);

        public Vector2 paintTiling = new Vector2(3.8f,.65f);

        [Header("Camera grade")]
        [Range(-4,4)] public float exposure = -.36f;
        [Range(0,.025f)] public float shadowLift = .000715f;
        [Range(0,.01f)] public float shadowGreenReduction = .00012f;
        [Range(0,.01f)] public float shadowBlueReduction = .0014f;
        [Range(-.5f,.5f)] public float middleGamma = .137f;
        [Range(-100,100)] public float contrast = 8;
        [Range(-100,100)] public float saturation = -10;
        public Color colorFilter = new Color(.95f,.97f,.98f,1);
        public Color shadows = new Color32(115,122,119,255);
        public Color highlights = new Color32(169,156,134,255);
        [Range(-100,100)] public float splitBalance = -15;
        [Range(0,1)] public float vignette = .33f;
        [Range(0,1)] public float vignetteSmoothness = .42f;
        [Range(0,1)] public float bloom = .36f;
        [Min(0)] public float bloomThreshold = .72f;
        [Range(0,1)] public float bloomScatter = .67f;
        [Range(0,1)] public float filmGrain = .22f;
        [Range(0,1)] public float aberration = .06f;
    }
}
