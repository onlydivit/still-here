using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StillHere.Hallway
{
    public sealed class FlashlightRig : MonoBehaviour
    {
        public Light spot, bounce;
        public Camera view;
        public Volume grade;
        [SerializeField] float lag = .1f, breathFrequency = .25f, breathDegrees = .4f;
        [SerializeField] float focusTime = .2f, defaultFocus = 1.45f;
        [SerializeField, Range(0, 1)] float bounceEdge = .92f;
        [SerializeField, Min(.05f)] float bounceOffset = .42f;
        [SerializeField, Range(0,1)] float bounceTowardLens = .67f;
        [SerializeField, Range(0,.4f)] float bounceDrop = .16f;
        Vector3 restPosition, lastForward, lagAngles, lagVelocity;
        Quaternion restRotation;
        float nextDip, baseIntensity, focusVelocity;
        DepthOfField focus;
        void Start()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            baseIntensity = spot.intensity;
            lastForward = view.transform.forward;
            nextDip = Time.time + Random.Range(20f,60f);
            grade.profile.TryGet(out focus);
        }
        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            Vector3 previous = view.transform.InverseTransformDirection(lastForward);
            Vector3 target = Vector3.ClampMagnitude(new Vector3(-previous.y, previous.x, 0) * Mathf.Rad2Deg * lag / dt, 5f);
            lagAngles = Vector3.SmoothDamp(lagAngles,target,ref lagVelocity,lag);
            float breath = Mathf.Sin(Time.time * breathFrequency * Mathf.PI*2);
            transform.localRotation = Quaternion.Euler(lagAngles + Vector3.right*(breath*breathDegrees)) * restRotation;
            transform.localPosition = restPosition + Vector3.up * (breath * .0015f);
            lastForward = view.transform.forward;
            float flicker = Mathf.Lerp(.97f,1.03f,Mathf.PerlinNoise(Time.time*3.7f,.37f));
            if (Time.time >= nextDip + .1f) nextDip = Time.time + Random.Range(20f,60f);
            spot.intensity = baseIntensity * flicker * (Time.time>=nextDip ? .7f : 1f);
            UpdateBounce();
            if (focus != null)
            {
                float distance = Physics.Raycast(view.transform.position,view.transform.forward,out var hit,15f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    ? Mathf.Max(.45f,hit.distance) : defaultFocus;
                focus.focusDistance.value = Mathf.SmoothDamp(focus.focusDistance.value,distance,ref focusVelocity,focusTime);
            }
        }
        public void UpdateBounce()
        {
            Vector3 origin=spot.transform.position;
            float spread=Mathf.Tan(spot.spotAngle*.5f*Mathf.Deg2Rad)*bounceEdge;
            Vector3 forward=spot.transform.TransformDirection(new Vector3(spread,-spread*.25f,1).normalized);
            if (Physics.Raycast(origin,forward,out var hit,spot.range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var fill = Vector3.Lerp(hit.point+hit.normal*bounceOffset,origin,bounceTowardLens);
                // Keep reflected light below the hotspot, even when the torch rolls.
                fill.y -= Mathf.Min(bounceDrop,Mathf.Max(0,fill.y-view.transform.root.position.y-.08f));
                bounce.transform.position=fill;
            }
            else bounce.transform.position=origin+forward*3;
        }
    }
}
