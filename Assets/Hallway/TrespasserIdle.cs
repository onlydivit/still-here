using UnityEngine;

namespace StillHere.Hallway
{
    public sealed class TrespasserIdle : MonoBehaviour
    {
        public Animator animator;
        public Transform facing, chest, neck, head, gazeTarget;
        public Transform[] eyes;
        public Transform crowbarGrip;
        public Vector3 gripOffset;
        public Vector3 gripEuler;
        [Range(0,24)] public float headRoll=13;
        [Range(-15,20)] public float neckPitch=6;
        [Range(.05f,1)] public float breathingHz=.22f;
        [Range(0,3)] public float breathingDegrees=.68f;
        public Vector2 twitchInterval=new Vector2(6,14);
        [Range(0,8)] public float twitchDegrees=2.4f;
        [Range(0,30)] public float gazeLimit=16;

        [SerializeField] Quaternion chestRest,neckRest,headRest;
        [SerializeField] bool hasRest;
        Quaternion chestBase,neckBase,headBase;
        Vector3 gripBase;
        Quaternion gripBaseRotation;
        float nextTwitch,twitchStart=-100;
        bool initialized;
        public void BindRest()
        {
            chestRest=chest.localRotation; neckRest=neck.localRotation; headRest=head.localRotation;
            hasRest=true;
        }
        void Awake() => Initialize();
        void Initialize()
        {
            if(initialized || !head || !neck || !chest) return;
            if(!hasRest) BindRest();
            chestBase=chestRest; neckBase=neckRest; headBase=headRest;
            gripBase=crowbarGrip.localPosition;
            gripBaseRotation=crowbarGrip.localRotation;
            nextTwitch=Time.time+Random.Range(twitchInterval.x,twitchInterval.y);
            initialized=true;
        }
        void Update()
        {
            // Remove the previous additive motion before Mecanim samples the next frame.
            if(initialized && animator.runtimeAnimatorController)
            {
                chest.localRotation=chestBase; neck.localRotation=neckBase; head.localRotation=headBase;
            }
        }
        void LateUpdate()
        {
            Initialize();
            if(!initialized) return;
            if(animator.runtimeAnimatorController)
            {
                chestBase=chest.localRotation; neckBase=neck.localRotation; headBase=head.localRotation;
            }
            if(Time.time>=nextTwitch)
            {
                twitchStart=Time.time;
                nextTwitch=Time.time+Random.Range(twitchInterval.x,twitchInterval.y);
            }
            float phase=Mathf.Clamp01((Time.time-twitchStart)/.24f);
            float twitch=Mathf.Sin(phase*Mathf.PI*2)*Mathf.Sin(phase*Mathf.PI)*twitchDegrees;
            Pose(Time.time,twitch);
        }
        public void Pose(float time,float twitch=0)
        {
            Initialize();
            if(!initialized) return;
            chest.localRotation=chestBase;
            neck.localRotation=neckBase;
            head.localRotation=headBase;
            float breath=Mathf.Sin(time*breathingHz*2*Mathf.PI);
            chest.rotation=Quaternion.AngleAxis(breath*breathingDegrees,facing.right)*chest.rotation;
            neck.rotation=Quaternion.AngleAxis(neckPitch,facing.right)*neck.rotation;
            head.rotation=Quaternion.AngleAxis(twitch,facing.up)*Quaternion.AngleAxis(headRoll,facing.forward)*head.rotation;
            foreach(var eye in eyes)
            {
                eye.localRotation=Quaternion.identity;
                if(!gazeTarget) continue;
                Quaternion neutral=eye.rotation;
                Vector3 aim=gazeTarget.position-eye.position;
                // Both pivots have a local +Z visual axis recorded during binding.
                eye.rotation=Quaternion.RotateTowards(neutral,Quaternion.FromToRotation(eye.forward,aim)*neutral,gazeLimit);
            }
            crowbarGrip.localPosition=gripBase+gripOffset;
            crowbarGrip.localRotation=gripBaseRotation*Quaternion.Euler(gripEuler);
        }
        public void RestoreBase()
        {
            if(!initialized) return;
            chest.localRotation=chestBase; neck.localRotation=neckBase; head.localRotation=headBase;
            foreach(var eye in eyes) eye.localRotation=Quaternion.identity;
        }
    }
}
