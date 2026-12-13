using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public sealed class Resident : MonoBehaviour
{
    public Transform[] rooms;
    public NavMeshData bakedHouse;
    NavMeshDataInstance surface;
    NavMeshAgent agent;
    Vector3 lastKnown;
    float wait, memory, decision, stride;
    int previousRoom = -1;
    enum Mood { Roam, Investigate, Hunt }
    Mood mood;
    AudioSource feet;
    Transform leftSleeve, rightSleeve, leftLeg, rightLeg;
    float gait;
    public void Prepare(Transform architecture)
    {
        route=new NavMeshPath();
        TrespasserAppearance.DressResident(transform);
        if (bakedHouse == null) bakedHouse = Bake(architecture);
        surface = NavMesh.AddNavMeshData(bakedHouse);
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.radius = .32f;
        agent.height = 1.85f;
        agent.speed = 1.28f;
        agent.angularSpeed = 240;
        agent.acceleration = 7;
        feet = HouseSound.Source(gameObject, 1);
        leftSleeve=transform.Find("Left sleeve"); rightSleeve=transform.Find("Right sleeve");
        leftLeg=transform.Find("Left trouser"); rightLeg=transform.Find("Right trouser");
        agent.Warp(transform.position);
    }
    public static NavMeshData Bake(Transform architecture)
    {
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(architecture, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
            new List<NavMeshBuildMarkup>(), sources);
        var settings = NavMesh.GetSettingsByIndex(0);
        return NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(new Vector3(0,2,0),new Vector3(40,10,40)),Vector3.zero,Quaternion.identity);
    }
    NavMeshPath route;
    float patrolSpeed, patrolTime, listenDelay;

    // Room centres form a seven-metre grid. Only shared walls carry quiet footsteps.
    internal static bool CanHear(Vector3 source, Vector3 listener, float noise, int keys, int chores)
    {
        if (noise <= .05f) return false;
        float distance = Vector3.Distance(source,listener);
        if (distance <= noise) return true;
        if (keys == 0 && chores == 0) return false;
        int dx = Mathf.Abs(Mathf.RoundToInt(source.x/7) - Mathf.RoundToInt(listener.x/7));
        int dz = Mathf.Abs(Mathf.RoundToInt(source.z/7) - Mathf.RoundToInt(listener.z/7));
        if (dx+dz > 1) return false;
        float reach = 7f + keys * 1.35f + chores * .55f;
        return distance <= reach * Mathf.Clamp(noise/1.6f,0,1.35f);
    }

    bool Navigate(Vector3 point)
    {
        if (!NavMesh.SamplePosition(point,out var hit,1.6f,agent.areaMask)) return false;
        if (!agent.CalculatePath(hit.position,route) || route.status!=NavMeshPathStatus.PathComplete) return false;
        return agent.SetPath(route);
    }

    void Patrol()
    {
        for (int attempt=0; attempt<12; attempt++)
        {
            int index=Random.Range(0,rooms.Length);
            if (previousRoom==index && rooms.Length>1) continue;
            var offset=Random.insideUnitCircle*2.65f;
            var point=rooms[index].position+new Vector3(offset.x,0,offset.y);
            if (!Navigate(point)) continue;
            previousRoom=index;
            patrolSpeed=Random.Range(.95f,1.85f);
            patrolTime=Random.Range(5f,22f);
            wait=Random.Range(.25f,3.6f);
            return;
        }
        wait=.5f;
    }

    public void Tick(Shift shift, float dt)
    {
        if (!agent.isOnNavMesh || dt<=0) return;
        Vector3 target=shift.transform.position;
        Vector3 eye=transform.position+Vector3.up*1.62f;
        Vector3 delta=target+Vector3.up*1.45f-eye;
        float gap=delta.magnitude;
        bool clear=!shift.Hidden && gap<(shift.Lit?9:5.2f)
            && !Physics.Linecast(eye,eye+delta,1<<0,QueryTriggerInteraction.Ignore);
        if(clear && gap<.85f) { shift.Caught(); return; }
        listenDelay-=dt;
        decision-=dt;
        if(clear && (gap<1.7f || Vector3.Angle(transform.forward,delta)<62))
        {
            if(mood!=Mood.Hunt) decision=0;
            mood=Mood.Hunt;
            memory=3;
            lastKnown=target;
        }
        else if(mood==Mood.Hunt && (shift.Hidden || (memory-=dt)<=0))
        {
            mood=Mood.Investigate;
            wait=Random.Range(1.5f,3f);
            decision=0;
        }
        if(!shift.Hidden && listenDelay<=0 && CanHear(target,transform.position,shift.NoiseRadius,shift.Keys,shift.Chores))
        {
            listenDelay=.55f;
            lastKnown=target;
            if(mood!=Mood.Hunt)
            {
                mood=Mood.Investigate;
                wait=Random.Range(1.5f,3f);
                decision=0;
            }
        }
        if(mood==Mood.Roam)
        {
            patrolTime-=dt;
            if(!agent.pathPending && (!agent.hasPath || agent.remainingDistance<.35f))
            {
                wait-=dt;
                if(wait<=0) Patrol();
            }
            else if(patrolTime<=0 && !agent.pathPending) Patrol();
        }
        else if(decision<=0)
        {
            decision=mood==Mood.Hunt?.22f:1f;
            if(!Navigate(lastKnown)) agent.ResetPath();
        }
        if(mood==Mood.Investigate && !agent.pathPending && (!agent.hasPath || agent.remainingDistance<.6f))
        {
            wait-=dt;
            if(wait<=0) { mood=Mood.Roam; agent.ResetPath(); }
        }
        agent.speed=mood==Mood.Hunt?3.25f:mood==Mood.Investigate?2.05f:patrolSpeed;
        float travel=agent.velocity.magnitude*dt;
        stride+=travel;
        gait+=travel*3.6f;
        float swing=Mathf.Sin(gait)*Mathf.Min(agent.velocity.magnitude,2)*11;
        if(leftSleeve) leftSleeve.localRotation=Quaternion.Euler(swing,0,0);
        if(rightSleeve) rightSleeve.localRotation=Quaternion.Euler(-swing,0,0);
        if(leftLeg) leftLeg.localRotation=Quaternion.Euler(-swing,0,0);
        if(rightLeg) rightLeg.localRotation=Quaternion.Euler(swing,0,0);
        if(stride>.88f) {stride=0; HouseSound.Play(feet,HouseSound.Step,.85f);}
    }
    void OnDestroy() { if(surface.valid) surface.Remove(); }
}

