using UnityEngine;

public sealed class Station : MonoBehaviour
{
    public enum Kind { Chore, Key, Exit }
    public Kind kind;
    public string label;
    public float seconds = 4f;
    [System.NonSerialized] public float progress;
    public bool Finished => progress >= 1f;
    public bool Work(float dt)
    {
        if (Finished) return false;
        progress = Mathf.Clamp01(progress + dt / Mathf.Max(seconds, .05f));
        return Finished;
    }
}
