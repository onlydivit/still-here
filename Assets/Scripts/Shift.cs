using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class Shift : MonoBehaviour
{
    public enum Phase { Title, Playing, Paused, Escaped, Caught }
    public Phase State { get; private set; }
    public Transform architecture, doorHinge;
    public Resident stranger;
    public Station[] stations;
    public bool Lit { get; private set; } = true;
    public float NoiseRadius { get; private set; }
    public static bool ReducedFlicker => PlayerPrefs.GetInt("steady",0)==1;
    public float Battery { get; private set; } = 100;
    public float Sensitivity = 2.2f, Brightness = 1, Volume = .72f;
    public int Keys { get; private set; }
    public int Chores { get; private set; }
    public int KeyTotal { get; private set; }
    public int ChoreTotal { get; private set; }
    public bool DoorOpen { get; private set; }
    public bool Checklist { get; private set; }
    public Station Focus { get; private set; }
    public string Notice { get; private set; }
    public readonly TouchControls Touch=new TouchControls();
    static bool replay;
    CharacterController body;
    Transform head;
    Light torch;
    AudioSource speaker;
    const float WalkSpeed = 2.55f, RunSpeed = 4.25f;
    Vector3 groundVelocity;
    int firstLookFrame;
    float pitch, fall, stepProgress, bobStrength, noticeUntil;
    void Awake()
    {
        HouseSound.Init();
        Sensitivity=PlayerPrefs.GetFloat("sensitivity",2.2f);
        Brightness=PlayerPrefs.GetFloat("brightness",1);
        Volume=PlayerPrefs.GetFloat("volume",.72f);
        body=gameObject.AddComponent<CharacterController>();
        body.height=1.78f; body.radius=.29f; body.center=Vector3.up*.90f;
        gameObject.layer=2;
        head=new GameObject("Eyes").transform;
        head.SetParent(transform,false); head.localPosition=Vector3.up*1.60f;
        var cam=head.gameObject.AddComponent<Camera>();
        cam.nearClipPlane=.045f; cam.fieldOfView=72; cam.farClipPlane=55;
        cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.018f,.024f,.027f);
        cam.tag="MainCamera";
        head.gameObject.AddComponent<AudioListener>();
        torch=new GameObject("Rechargeable torch").AddComponent<Light>();
        torch.transform.SetParent(head,false); torch.transform.localPosition=new Vector3(-.23f,-.16f,.44f);
        torch.transform.localRotation=Quaternion.LookRotation(new Vector3(.23f,.16f,3.8f));
        torch.type=LightType.Spot; torch.spotAngle=53; torch.innerSpotAngle=28;
        torch.range=17; torch.intensity=1.85f; torch.color=new Color(1,.94f,.83f); torch.shadows=LightShadows.Hard;
        if(TouchControls.Mobile)
        {
            Application.targetFrameRate=30;
            cam.allowHDR=false;
            torch.renderMode=LightRenderMode.ForcePixel;
            torch.shadowResolution=UnityEngine.Rendering.LightShadowResolution.Medium;
            QualitySettings.shadowDistance=17;
        }
        TrespasserAppearance.AttachTorch(torch.transform);
        speaker=HouseSound.Source(gameObject,0);
        var rain=HouseSound.Source(gameObject,0); rain.clip=HouseSound.Hum; rain.volume=.19f; rain.loop=true; rain.Play();
        foreach(var s in stations) { if(s.kind==Station.Kind.Key) KeyTotal++; if(s.kind==Station.Kind.Chore) ChoreTotal++; }
        ApplySettings();
        TrespasserAppearance.FurnishEntry(architecture);
        FindShelters();
        stranger.Prepare(architecture);
        Change(replay?Phase.Playing:Phase.Title); replay=false;
    }
    public void ApplySettings()
    {
        AudioListener.volume=Volume;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.116f,.129f,.15f)*Brightness;
        RenderSettings.reflectionIntensity=.19f;
        QualitySettings.pixelLightCount=TouchControls.Mobile?3:8;
    }
    public void SaveSettings()
    {
        PlayerPrefs.SetFloat("volume",Volume); PlayerPrefs.SetFloat("brightness",Brightness);
        PlayerPrefs.SetFloat("sensitivity",Sensitivity); PlayerPrefs.Save();
    }
    public void Change(Phase phase)
    {
        if(State==Phase.Title && phase==Phase.Playing)
            Message(TouchControls.Mobile ? "Find four keys and do four jobs. Tap HIDE near beds or cupboards." : "WASD move    Shift run    E use    F torch    H hide by beds or cupboards    Tab checklist");
        State=phase; Checklist=false; Touch.Reset();
        bool playing=phase==Phase.Playing;
        if (playing) firstLookFrame = Time.frameCount + 3;
        Time.timeScale=playing?1:0;
        AudioListener.pause=!playing;
        Cursor.lockState=playing && !TouchControls.Mobile?CursorLockMode.Locked:CursorLockMode.None;
        Cursor.visible=!playing;
    }
    public void Caught() => Change(Phase.Caught);
    public void Retry() { replay=true; Time.timeScale=1; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
    void OnApplicationPause(bool paused) { if(paused && State==Phase.Playing) Change(Phase.Paused); }
    void OnApplicationFocus(bool focus) { if(!focus && State==Phase.Playing) Change(Phase.Paused); }
    void OnDestroy() { Time.timeScale=1; AudioListener.pause=false; }
    void Message(string text) { Notice=text; noticeUntil=Time.time+2.5f; }
    void Update()
    {
        if(TouchControls.Mobile && State==Phase.Playing) Touch.Read(true);
        if(Touch.Pause || Input.GetKeyDown(KeyCode.Escape))
        {
            var ui=GetComponent<ShiftUI>();
            if(ui && ui.SettingsOpen) { ui.CloseSettings(); return; }
            if(State==Phase.Playing) Change(Phase.Paused);
            else if(State==Phase.Paused) Change(Phase.Playing);
            return;
        }
        if(State!=Phase.Playing) return;
        float dt=Time.deltaTime;
        if(Time.time>noticeUntil) Notice="";
        if (UpdateShelter(dt)) return;
        Checklist=Touch.Sheet || Input.GetKey(KeyCode.Tab);
        if (Time.frameCount >= firstLookFrame && (TouchControls.Mobile || Cursor.lockState == CursorLockMode.Locked))
        {
            Vector2 look=TouchControls.Mobile ? Touch.Look : new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
            transform.Rotate(0, Mathf.Clamp(look.x * Sensitivity, -35f, 35f), 0);
            pitch = Mathf.Clamp(pitch - Mathf.Clamp(look.y * Sensitivity, -25f, 25f), -83f, 83f);
        }
        head.localRotation=Quaternion.Euler(pitch,0,0);
        MovePlayer(dt);
        if((Touch.Torch || Input.GetKeyDown(KeyCode.F)) && (Lit || Battery>=8)) { Lit=!Lit; HouseSound.Play(speaker,HouseSound.Switch,.75f); }
        Battery=Mathf.Clamp(Battery+dt*(Lit?-2.8f:6.5f),0,100);
        if(Battery<=0) Lit=false;
        torch.enabled=Lit;
        Focus=null;
        if(Physics.Raycast(head.position,head.forward,out var hit,2.8f,~(1<<2),QueryTriggerInteraction.Collide))
            Focus=hit.collider.GetComponentInParent<Station>();
        if(Focus && !Focus.Finished && (Touch.Use || Input.GetKey(KeyCode.E)))
        {
            if(Focus.kind==Station.Kind.Exit)
            {
                if(Keys==KeyTotal && Chores==ChoreTotal && !DoorOpen)
                { DoorOpen=true; Message("Unlocked. Step outside."); HouseSound.Play(speaker,HouseSound.Key,.8f); }
            }
            else
            {
                NoiseRadius=Mathf.Max(NoiseRadius, Focus.kind==Station.Kind.Chore?3.6f:1);
                if(Focus.Work(dt))
                {
                    if(Focus.kind==Station.Kind.Key) { Keys++; NoiseRadius=4; Focus.gameObject.SetActive(false); }
                    else Chores++;
                    Message(Focus.label+"  ✓"); HouseSound.Play(speaker,HouseSound.Key,.65f);
                }
            }
        }
        if(DoorOpen)
        {
            doorHinge.localRotation=Quaternion.RotateTowards(doorHinge.localRotation,Quaternion.Euler(0,100,0),95*dt);
            if(transform.position.z < -10.82f) { Change(Phase.Escaped); return; }
        }
        stranger.Tick(this,dt);
    }

    void MovePlayer(float dt)
    {
        if (dt <= 0) return;
        var input = TouchControls.Mobile ? Touch.Move : new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                                (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0)).normalized;
        bool running = input.y > 0 && (Touch.Run || Input.GetKey(KeyCode.LeftShift));
        float forwardSpeed = running ? RunSpeed : WalkSpeed;
        var target = transform.right * (input.x * WalkSpeed * .83f)
                   + transform.forward * (input.y * (input.y < 0 ? WalkSpeed * .72f : forwardSpeed));
        float acceleration = target.sqrMagnitude < groundVelocity.sqrMagnitude ? 10f : 8f;
        groundVelocity = Vector3.MoveTowards(groundVelocity, target, acceleration * dt);
        fall = body.isGrounded ? -2f : Mathf.Max(-16f, fall - 18f * dt);
        body.Move((groundVelocity + Vector3.up * fall) * dt);

        // Use the controller's displacement after sliding along walls.
        groundVelocity = Vector3.ProjectOnPlane(body.velocity, Vector3.up);
        float speed = body.isGrounded ? groundVelocity.magnitude : 0f;
        float effort = Mathf.InverseLerp(WalkSpeed, RunSpeed, speed);
        NoiseRadius = Mathf.Clamp01(speed / WalkSpeed) * Mathf.Lerp(1.6f, 6.4f, effort);
        float stepLength = Mathf.Lerp(.82f, 1.12f, effort);
        stepProgress += speed * dt / stepLength;
        if (stepProgress >= 1f)
        {
            stepProgress %= 1f;
            HouseSound.Play(speaker, HouseSound.Step, Mathf.Lerp(.42f, .72f, effort));
        }
        bobStrength = Mathf.MoveTowards(bobStrength, Mathf.Clamp01(speed / RunSpeed), 4f * dt);
        float bob = Mathf.Sin(stepProgress * 2f * Mathf.PI) * .028f * bobStrength;
        head.localPosition = Vector3.up * (1.60f + bob);
    }
}
