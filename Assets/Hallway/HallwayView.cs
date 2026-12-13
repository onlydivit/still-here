using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StillHere.Hallway
{
    [ExecuteAlways]
    public sealed class HallwayView : MonoBehaviour
    {
        public RenderPipelineAsset hallwayPipeline;
        public Camera view;
        public CharacterController walker;
        [SerializeField] float walkSpeed=1.5f, runSpeed=3.1f, acceleration=4.2f, sensitivity=1.8f;
        readonly TouchControls touch=new TouchControls();
        UniversalRenderPipelineAsset mobilePipeline;
        RenderPipelineAsset previous;
        Vector3 velocity;
        float pitch, heading;
        bool ownsPipeline;
        void OnEnable() => ApplyPipeline();
        public void ApplyPipeline()
        {
            if (!hallwayPipeline || ownsPipeline) return;
            previous=QualitySettings.renderPipeline;
            if(Application.isPlaying && TouchControls.Mobile)
            {
                Application.targetFrameRate=30;
                mobilePipeline=Instantiate((UniversalRenderPipelineAsset)hallwayPipeline);
                mobilePipeline.renderScale=.75f;
                mobilePipeline.shadowDistance=12;
                mobilePipeline.additionalLightsShadowmapResolution=1024;
                var data=view.GetUniversalAdditionalCameraData();
                data.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
                data.renderPostProcessing=false;
            }
            QualitySettings.renderPipeline=mobilePipeline ? mobilePipeline : hallwayPipeline;
            ownsPipeline=true;
        }
        void OnDisable()
        {
            if (ownsPipeline && (QualitySettings.renderPipeline==hallwayPipeline || (mobilePipeline && QualitySettings.renderPipeline==mobilePipeline))) QualitySettings.renderPipeline=previous;
            if(mobilePipeline) Destroy(mobilePipeline);
            touch.Reset();
            ownsPipeline=false;
            if(Application.isPlaying) Cursor.lockState=CursorLockMode.None;
        }
        void Start()
        {
            if(!Application.isPlaying) return;
            pitch=Mathf.DeltaAngle(0,view.transform.localEulerAngles.x);
            heading=transform.eulerAngles.y;
        }
        void OnGUI()
        {
            if(!Application.isPlaying || !TouchControls.Mobile) return;
            GUI.matrix=TouchControls.Matrix;
            touch.Draw(false);
        }
        void Update()
        {
            if(!Application.isPlaying || !walker) return;
            bool mobile=TouchControls.Mobile;
            if(mobile) touch.Read(false);
            else if(Input.GetMouseButtonDown(0)) Cursor.lockState=CursorLockMode.Locked;
            if(Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState=CursorLockMode.None;
            if(!mobile && Cursor.lockState!=CursorLockMode.Locked) return;
            heading+=(mobile?touch.Look.x:Mathf.Clamp(Input.GetAxisRaw("Mouse X"),-12,12))*sensitivity;
            pitch=Mathf.Clamp(pitch-(mobile?touch.Look.y:Mathf.Clamp(Input.GetAxisRaw("Mouse Y"),-12,12))*sensitivity,-75,75);
            transform.rotation=Quaternion.Euler(0,heading,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            Vector3 input=mobile?new Vector3(touch.Move.x,0,touch.Move.y):new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"));
            float speed=(mobile?touch.Run:Input.GetKey(KeyCode.LeftShift)) && input.z>0 ? runSpeed : walkSpeed;
            Vector3 target=transform.TransformDirection(Vector3.ClampMagnitude(input,1))*speed;
            velocity=Vector3.MoveTowards(velocity,target,acceleration*Time.deltaTime);
            walker.SimpleMove(velocity);
        }
    }
}
