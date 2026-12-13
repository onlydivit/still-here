using UnityEngine;

// Each finger keeps its initial role until release, even across the screen centre.
public sealed class TouchControls
{
    public static bool Mobile => Application.isMobilePlatform;
    public static Rect Safe => Mobile && Screen.safeArea.width > 0 && Screen.safeArea.height > 0
        ? Screen.safeArea : new Rect(0,0,Screen.width,Screen.height);
    public static float Scale => Mathf.Min(Safe.width/960f,Safe.height/640f);
    public static Matrix4x4 Matrix => Matrix4x4.TRS(
        new Vector3(Safe.x,Screen.height-Safe.yMax,0),Quaternion.identity,Vector3.one*Scale);

    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool Run { get; private set; }
    public bool Hide { get; private set; }
    public bool Use { get; private set; }
    public bool Torch { get; private set; }
    public bool Pause { get; private set; }
    public bool Sheet { get; private set; }

    public bool ShowHide;
    int left=-1, right=-1, action=-1;
    Vector2 origin;
    static float Width => Safe.width/Scale;
    static float Height => Safe.height/Scale;
    static Rect SheetBox => new Rect(Width-372,10,124,66);
    static Rect TorchBox => new Rect(Width-238,10,116,66);
    static Rect PauseBox => new Rect(Width-112,10,102,66);
    static Rect HideBox => new Rect(Width-194,Height-244,164,78);
    static Rect UseBox => new Rect(Width-194,Height-150,164,104);
    static Vector2 Home => new Vector2(145,Height-145);

    public void Reset()
    {
        left=right=action=-1;
        Move=Look=Vector2.zero;
        Hide=Torch=Use=Pause=Run=Sheet=false;
    }

    public void Read(bool shift)
    {
        Look=Vector2.zero;
        Hide=Torch=Pause=false;
        if(Input.touchCount==0)
        {
            left=right=action=-1;
            Run=Use=false;
            Move=Vector2.zero;
        }
        for(int i=0;i<Input.touchCount;i++)
        {
            var t=Input.GetTouch(i);
            var point=new Vector2(t.position.x-Safe.x,Safe.yMax-t.position.y)/Scale;
            Sample(t.fingerId,t.phase,point,t.deltaPosition/Scale,shift);
        }
    }

    internal void Sample(int id,TouchPhase phase,Vector2 point,Vector2 delta,bool shift)
    {
        if(phase==TouchPhase.Ended || phase==TouchPhase.Canceled)
        {
            if(id==left){left=-1; Move=Vector2.zero; Run=false;}
            if(id==right) right=-1;
            if(id==action){action=-1; Use=false;}
            return;
        }
        if(phase==TouchPhase.Began)
        {
            if(shift && ShowHide && HideBox.Contains(point)) { Hide=true; return; }
            if(shift && PauseBox.Contains(point)) { Pause=true; return; }
            if(shift && TorchBox.Contains(point)) { Torch=true; return; }
            if(shift && SheetBox.Contains(point)) { Sheet=!Sheet; return; }
            if(shift && UseBox.Contains(point))
            {
                if(action<0) action=id;
            }
            else if(point.x<Width*.5f)
            {
                if(left<0) {left=id; origin=point;}
            }
            else if(right<0) right=id;
        }
        if(id==action) Use=UseBox.Contains(point);
        if(id==right && phase==TouchPhase.Moved) Look=delta*.105f;
        if(id==left)
        {
            var drag=Vector2.Scale(point-origin,new Vector2(1,-1));
            Move=drag.normalized*Mathf.InverseLerp(9,78,drag.magnitude);
            Run=drag.y>(Run?94:116);
        }
    }

    static void Pad(Rect rect,string text,bool active,GUIStyle style)
    {
        Color tint=active ? new Color(.52f,.33f,.14f,.88f) : new Color(.04f,.05f,.05f,.68f);
        GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,16);
        GUI.Label(rect,text,style);
    }
    GUIStyle label;
    public void Draw(bool shift,bool available=false,bool hidden=false)
    {
        if(label==null) label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=21,fontStyle=FontStyle.Bold};
        if(available || hidden) Pad(HideBox,hidden?"LEAVE":"HIDE",true,label);
        if(hidden) { Pad(PauseBox,"PAUSE",false,label); return; }
        var centre=left<0?Home:origin;
        var thumb=centre+new Vector2(Move.x,-Move.y)*65;
        GUI.DrawTexture(new Rect(centre.x-95,centre.y-95,190,190),Texture2D.whiteTexture,
            ScaleMode.StretchToFill,true,0,new Color(1,1,1,.29f),3,95);
        GUI.DrawTexture(new Rect(thumb.x-33,thumb.y-33,66,66),Texture2D.whiteTexture,
            ScaleMode.StretchToFill,true,0,new Color(.95f,.8f,.58f,.62f),0,33);
        GUI.Label(new Rect(centre.x-100,centre.y-135,200,35),Run?"RUNNING":"↑ RUN",label);
        if(!shift) return;
        Pad(SheetBox,"SHEET",Sheet,label);
        Pad(TorchBox,"TORCH",Torch,label);
        Pad(PauseBox,"PAUSE",false,label);
        Pad(UseBox,"HOLD\nUSE",Use,label);
    }
}
