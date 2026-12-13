using UnityEngine;
public sealed class ShiftUI : MonoBehaviour
{
    Shift shift;
    GUIStyle title,body,eyebrow;
    static readonly Color amber=new Color(.91f,.72f,.45f);
    Texture2D logo, hallway, fade;
    GUIStyle menu;
    public bool SettingsOpen {get; private set;}
    public void CloseSettings() { shift.SaveSettings(); SettingsOpen=false; }

    void Awake()
    {
        shift=GetComponent<Shift>();
        logo=Resources.Load<Texture2D>("StillHere");
        hallway=Resources.Load<Texture2D>("TitleHall");
        fade=new Texture2D(128,1,TextureFormat.RGBA32,false);
        fade.wrapMode=TextureWrapMode.Clamp;
        for(int i=0;i<128;i++) fade.SetPixel(i,0,new Color(0,0,0,Mathf.SmoothStep(1,0,i/127f)));
        fade.Apply();
    }
    void OnDestroy() { if(fade) Destroy(fade); }
    void Styles()
    {
        if(title!=null)return;
        title=new GUIStyle(GUI.skin.label){fontSize=72,fontStyle=FontStyle.Bold};
        body=new GUIStyle(GUI.skin.label){fontSize=19,wordWrap=true};
        eyebrow=new GUIStyle(GUI.skin.label){fontSize=15,fontStyle=FontStyle.Bold};
        eyebrow.normal.textColor=amber;
        menu=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=22,fontStyle=FontStyle.Bold};
        menu.normal.textColor=new Color(1,.92f,.8f);
        menu.hover.textColor=Color.white;
    }
    static void Panel(Rect r,Color color)
    {Color prev=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=prev;}
    void OnGUI()
    {
        Styles();
        bool mobile=TouchControls.Mobile;
        float scale=TouchControls.Scale;
        GUI.matrix=TouchControls.Matrix;
        float width=TouchControls.Safe.width/scale,height=TouchControls.Safe.height/scale;
        if(shift.State==Shift.Phase.Playing)
        {
            if(shift.Hidden)
            {
                GUI.matrix=Matrix4x4.identity;
                float w=Screen.width,h=Screen.height;
                if(shift.UnderBed)
                {
                    Panel(new Rect(0,0,w,h*.33f),Color.black);
                    Panel(new Rect(0,h*.67f,w,h*.33f),Color.black);
                }
                else
                {
                    Panel(new Rect(0,0,w*.41f,h),Color.black);
                    Panel(new Rect(w*.59f,0,w*.41f,h),Color.black);
                }
                GUI.matrix=TouchControls.Matrix;
                Panel(new Rect(width/2-185,height-78,370,55),new Color(0,0,0,.9f));
                GUI.Label(new Rect(width/2-185,height-78,370,55),mobile?"HIDDEN":"HIDDEN     /     H   Leave",menu);
                if(mobile) shift.Touch.Draw(true,false,true);
                return;
            }
            if(shift.CanHide && !mobile)
                GUI.Label(new Rect(24,height-125,width-48,35),shift.UnderBed?"H    Hide under bed":"H    Hide inside cupboard",eyebrow);
            GUI.Label(new Rect(24,16,400,30),"KEYS   "+shift.Keys+" / "+shift.KeyTotal+"       JOBS   "+shift.Chores+" / "+shift.ChoreTotal,eyebrow);
            GUI.Label(new Rect(mobile?360:width-230,16,220,30),(shift.Lit?"TORCH  ":"CHARGING  ")+Mathf.RoundToInt(shift.Battery)+"%",eyebrow);
            var centre=new Vector2((Screen.width*.5f-TouchControls.Safe.x)/scale,(TouchControls.Safe.yMax-Screen.height*.5f)/scale);
            Panel(new Rect(centre.x-2,centre.y-2,4,4),Color.white);
            var focus=shift.Focus;
            string prompt="";
            if(focus)
            {
                if(focus.kind==Station.Kind.Exit)
                    prompt=shift.DoorOpen?"Step outside":shift.Keys==shift.KeyTotal && shift.Chores==shift.ChoreTotal?(mobile?"Hold USE to unlock":"E   Unlock the front door"):"Locked    •    Finish your checklist and find all four keys";
                else prompt=focus.Finished?"Finished    "+focus.label:(mobile?"Hold USE    ":"Hold E    ")+focus.label+"    "+Mathf.RoundToInt(focus.progress*100)+"%";
            }
            if(mobile)
            {
                shift.Touch.Draw(true,shift.CanHide);
                GUI.Label(new Rect(255,height-128,width-475,68),prompt,body);
                GUI.Label(new Rect(255,height-60,width-475,55),shift.Notice??"",eyebrow);
            }
            else
            {
            GUI.Label(new Rect(24,height-83,width-48,35),prompt,body);
            GUI.Label(new Rect(24,height-43,width-48,30),string.IsNullOrEmpty(shift.Notice)?"TAB   Shift sheet":shift.Notice,eyebrow);
            }
            if(shift.Checklist)
            {
                Panel(new Rect(24,66,372,395),new Color(.04f,.055f,.055f,.94f));
                GUI.Label(new Rect(45,85,330,30),"OVERNIGHT SHIFT SHEET",eyebrow);
                int y=126;
                foreach(var s in shift.stations)
                {
                    if(s.kind==Station.Kind.Exit)continue;
                    GUI.Label(new Rect(45,y,345,33),(s.Finished?"[x]  ":"[  ]  ")+s.label+(s.progress>0&&!s.Finished?"  "+Mathf.RoundToInt(100*s.progress)+"%":""),body); y+=33;
                }
            }
            return;
        }
        DrawMenu(width,height,mobile);
    }

    bool Choice(Rect r,string text,bool primary=false)
    {
        bool hover=r.Contains(Event.current.mousePosition);
        Color ink=primary?new Color(.63f,.045f,.036f):new Color(.09f,.078f,.07f);
        Panel(r,hover?Color.Lerp(ink,amber,.24f):ink);
        Panel(new Rect(r.x,r.y,r.width,1),primary?new Color(.98f,.23f,.1f):new Color(.44f,.37f,.29f));
        return GUI.Button(r,text,menu);
    }

    void DrawMenu(float width,float height,bool mobile)
    {
        GUI.matrix=Matrix4x4.identity;
        float w=Screen.width,h=Screen.height;
        Panel(new Rect(0,0,w,h),Color.black);
        float artWidth=Mathf.Max(w*.86f,h*1.78f);
        var art=new Rect(w*.72f-artWidth*.5f,0,artWidth,artWidth/1.78f);
        GUI.DrawTexture(art,hallway);
        Panel(new Rect(0,0,w,h),new Color(0,0,0,.24f));
        Panel(new Rect(0,0,w*.39f,h),Color.black);
        GUI.DrawTexture(new Rect(w*.39f,0,w*.26f,h),fade);
        GUI.matrix=TouchControls.Matrix;
        float centre=width*.228f;
        float y=(height-610)*.5f;
        if(SettingsOpen)
        {
            float x=Mathf.Max(20,centre-200);
            Panel(new Rect(x-15,y+38,462,516),new Color(.018f,.014f,.012f,.96f));
            GUI.Label(new Rect(x,y+55,420,90),"Settings",title);
            shift.Sensitivity=Slider(x,y+180,"Look sensitivity",shift.Sensitivity,.5f,5);
            shift.Brightness=Slider(x,y+243,"Brightness",shift.Brightness,.5f,2);
            shift.Volume=Slider(x,y+306,"Volume",shift.Volume,0,1);
            if(GUI.changed) shift.ApplySettings();
            if(Choice(new Rect(x,y+360,410,60),Shift.ReducedFlicker?"Reduce flicker   ON":"Reduce flicker   OFF"))
                PlayerPrefs.SetInt("steady",Shift.ReducedFlicker?0:1);
            if(Choice(new Rect(x,y+455,410,65),"BACK",true)) CloseSettings();
            return;
        }
        bool first=shift.State==Shift.Phase.Title;
        bool paused=shift.State==Shift.Phase.Paused;
        float size=first?370:305;
        GUI.DrawTexture(new Rect(centre-size/2,y+8,size,size),logo);
        if(!first) GUI.Label(new Rect(centre-190,y+315,380,60),
            paused?"Shift paused":shift.State==Shift.Phase.Caught?"Found you.":"You escaped.",menu);
        if(Choice(new Rect(centre-142,y+392,284,68),first?"PLAY":paused?"RESUME":"PLAY AGAIN",true))
        {
            if(first || paused) shift.Change(Shift.Phase.Playing);
            else shift.Retry();
        }
        if(Choice(new Rect(centre-142,y+473,284,63),"SETTINGS")) SettingsOpen=true;
        if(!mobile && GUI.Button(new Rect(centre-90,y+548,180,48),"QUIT",menu)) Application.Quit();
    }

    float Slider(float x,float y,string label,float value,float min,float max)
    {
        GUI.Label(new Rect(x,y,185,28),label,body);
        return GUI.HorizontalSlider(new Rect(x+190,y+9,220,22),value,min,max);
    }
}

