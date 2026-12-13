using UnityEngine;

namespace StillHere.Hallway
{
    public sealed class ReferenceOverlay : MonoBehaviour
    {
        public Texture2D reference;
        [Range(0,1)] public float opacity=.35f;
        public bool visible;
        public bool HandleKey(Event key)
        {
            if(key.type!=EventType.KeyDown) return false;
            switch(key.keyCode)
            {
                case KeyCode.F1: visible=!visible; break;
                case KeyCode.LeftBracket: opacity=Mathf.Clamp01(opacity-.05f); break;
                case KeyCode.RightBracket: opacity=Mathf.Clamp01(opacity+.05f); break;
                default: return false;
            }
            return true;
        }
        void OnGUI()
        {
            if(HandleKey(Event.current)) Event.current.Use();
            if(!visible || !reference) return;
            var original=GUI.color;
            GUI.color=new Color(1,1,1,opacity);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),reference,ScaleMode.ScaleToFit);
            GUI.color=original;
        }
    }
}
