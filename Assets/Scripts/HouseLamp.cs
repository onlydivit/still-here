using UnityEngine;
public sealed class HouseLamp : MonoBehaviour
{
    public Color tint = new Color(1,.68f,.39f);
    public float strength = 1.3f;
    public bool flickers;
    Light bulb;
    void Awake()
    {
        bulb = gameObject.AddComponent<Light>();
        bulb.color = tint;
        strength *= .36f;
        bulb.range = 5.8f;
        bulb.intensity = strength;
    }
    void Update()
    {
        if (flickers) bulb.intensity = strength * (Shift.ReducedFlicker ? 1f : Mathf.Lerp(.72f,1f,Mathf.PerlinNoise(Time.time*4,13)));
    }
}
