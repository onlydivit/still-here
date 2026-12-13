using System.Collections.Generic;
using UnityEngine;

public sealed partial class Shift
{
    readonly List<Collider> shelters=new List<Collider>();
    Collider shelter;
    Vector3 exitPosition;
    Quaternion exitRotation;
    bool restoreLight;
    public bool Hidden {get; private set;}
    public bool CanHide => shelter && !Hidden;
    public bool UnderBed => shelter && shelter.name=="Bed frame";

    void FindShelters()
    {
        foreach(var item in architecture.GetComponentsInChildren<Collider>())
            if(item.name=="Bed frame" || item.name=="Cabinet") shelters.Add(item);
    }

    Collider NearbyShelter()
    {
        foreach(var item in shelters)
        {
            var bounds=item.bounds;
            var point=transform.position;
            point.y=bounds.center.y;
            if((bounds.ClosestPoint(point)-point).sqrMagnitude>1.45f*1.45f) continue;
            if(item.name=="Cabinet" && point.z>bounds.min.z) continue;
            // The player must be on the same side of every partition as the furniture.
            var start=transform.position+Vector3.up*1.25f;
            if(!Physics.Linecast(start,bounds.center+Vector3.up*1.25f,1<<0,QueryTriggerInteraction.Ignore))
                return item;
        }
        return null;
    }

    bool UpdateShelter(float dt)
    {
        if(!Hidden) shelter=NearbyShelter();
        Touch.ShowHide=shelter!=null;
        if(shelter && (Touch.Hide || Input.GetKeyDown(KeyCode.H)))
        {
            if(Hidden) LeaveShelter();
            else EnterShelter();
        }
        if(!Hidden) return false;
        Battery=Mathf.Min(100,Battery+dt*6.5f);
        stranger.Tick(this,dt);
        return true;
    }

    void EnterShelter()
    {
        exitPosition=transform.position;
        exitRotation=transform.rotation;
        restoreLight=Lit;
        Lit=false;
        torch.gameObject.SetActive(false);
        Hidden=true;
        NoiseRadius=0;
        Focus=null;
        Checklist=false;
        Touch.Reset();
        groundVelocity=Vector3.zero;
        fall=bobStrength=stepProgress=0;
        body.enabled=false;
        var bounds=shelter.bounds;
        var opening=bounds.center;
        var direction=Vector3.back;
        if(UnderBed && exitPosition.x<bounds.min.x)
        {
            direction=Vector3.left;
            opening.x=bounds.min.x;
        }
        else opening.z=bounds.min.z;
        opening.y=exitPosition.y;
        transform.SetPositionAndRotation(opening+direction*.11f,Quaternion.LookRotation(direction));
        head.localPosition=Vector3.up*(UnderBed?.16f:.54f);
        head.localRotation=Quaternion.Euler(UnderBed?-9:-5,0,0);
    }

    void LeaveShelter()
    {
        transform.SetPositionAndRotation(exitPosition,exitRotation);
        head.localPosition=Vector3.up*1.6f;
        head.localRotation=Quaternion.Euler(pitch,0,0);
        body.enabled=true;
        Hidden=false;
        Touch.Reset();
        Lit=restoreLight;
        torch.gameObject.SetActive(true);
        firstLookFrame=Time.frameCount+2;
    }
}
