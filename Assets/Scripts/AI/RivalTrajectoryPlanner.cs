using System.Collections.Generic;
using UnityEngine;

// A transparent supervisor around PPO, not another learned policy. Predicts
// short driving arcs at the real motor's steering rate before accepting them.
public sealed class RivalTrajectoryPlanner : MonoBehaviour
{
    public int Corrections { get; private set; }
    public int HazardAvoidances { get; private set; }
    public int Plans { get; private set; }
    public int CurveBrakes { get; private set; }
    public int BoostCuts { get; private set; }
    public bool SafeToAccelerate { get; private set; } = true;
    public bool TargetingBonus { get; private set; }
    public string Decision { get; private set; } = "Conduite du modèle";
    public Vector3 Aim { get; private set; }
    Player kart;
    RivalRaceTactics tactics;
    Rigidbody body;
    ItemManager inventory;
    TrackProgress progress;
    readonly RaycastHit[] hits = new RaycastHit[64];
    readonly Dictionary<Vector2Int, bool> road = new Dictionary<Vector2Int, bool>();
    readonly Dictionary<Vector2Int,float> heights=new Dictionary<Vector2Int,float>();
    System.IO.StreamWriter trace;
    Vector3[] route;
    int[] bonusIndices;
    Vector3? activeBonus;
    float bonusDistance,cornerMinimum;
    Transform lastRoute;
    float nextPlan, savedTurn, savedPedal;
    bool savedDrift;
    readonly List<MovingHazard> hazards = new List<MovingHazard>();
    readonly Dictionary<Collider, MotionSample> previous = new Dictionary<Collider, MotionSample>();
    struct MotionSample { public Vector3 position; public float time; }
    struct MovingHazard { public Vector3 position, velocity; public float radius; }
    struct Assessment { public float score, danger; }

    void Awake()
    {
        kart=GetComponent<Player>(); body=GetComponent<Rigidbody>(); tactics=GetComponent<RivalRaceTactics>();
        inventory=GetComponent<ItemManager>();progress=GetComponent<TrackProgress>();
        cornerMinimum=float.TryParse(KartRunSettings.Argument("duel-corner-speed","70"),
            System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float corner)?Mathf.Clamp(corner,50,85):70;
    }

    public bool RoadAt(Vector3 point)
    {
        var key=new Vector2Int(Mathf.RoundToInt(point.x),Mathf.RoundToInt(point.z));
        if(road.TryGetValue(key,out bool value))return value;
        float nearest=float.PositiveInfinity; bool valid=false;float height=point.y;
        int count=Physics.RaycastNonAlloc(point+Vector3.up*20,Vector3.down,hits,50,kart.mask,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
        {
            var hit=hits[i];
            if(hit.transform.IsChildOf(transform) || hit.normal.y<.4f || hit.distance>=nearest)continue;
            if(!hit.collider.CompareTag("Ground") && !hit.collider.CompareTag("Dirt") &&
                !hit.collider.CompareTag("TrickCollider") && !hit.collider.CompareTag("GliderPanel"))continue;
            nearest=hit.distance; valid=!hit.collider.CompareTag("Dirt");height=hit.point.y+.8f;
        }
        road[key]=valid;
        heights[key]=height;
        return valid;
    }
    public Vector3 OnSurface(Vector3 point)
    {
        RoadAt(point);point.y=heights[new Vector2Int(Mathf.RoundToInt(point.x),Mathf.RoundToInt(point.z))];return point;
    }
    public void Guide(ref float turn,ref float pedal,ref bool drift)
    {
        if(KartRunSettings.Argument("duel-planner","1")=="0" || MooMooRival.LearningSession ||
            (!kart.grounded && !kart.trickBoostPending && kart.Boost_time<=0) || kart.GLIDER_FLY || kart.JUMP_PANEL || kart.HitByBanana_ || kart.HitByShell_ ||
            inventory.isBullet || !tactics.NavigationPath || kart.REALCURRENTSPEED<12)return;
        if(Time.fixedTime<nextPlan){turn=savedTurn;pedal=savedPedal;drift=savedDrift;return;}
        nextPlan=Time.fixedTime+.099f;
        Plans++;
        if(lastRoute!=tactics.NavigationPath)
        {
            lastRoute=tactics.NavigationPath;route=new Vector3[lastRoute.childCount];
            for(int i=0;i<route.Length;i++)route[i]=lastRoute.GetChild(i).position;
            bonusIndices=new int[tactics.BonusTargets.Length];
            for(int i=0;i<bonusIndices.Length;i++)bonusIndices[i]=Nearest(tactics.BonusTargets[i]);
        }
        float speed=Mathf.Max(20,Vector3.ProjectOnPlane(body.linearVelocity,Vector3.up).magnitude);
        int nearest=Nearest(transform.position);
        Aim=Target(nearest,Mathf.Clamp(speed*.5f,18,60));
        // Keep a selected ramp until reached or clearly passed. Selecting a
        // nearer route node after its centre must not cancel the goal early.
        if(activeBonus.HasValue)
        {
            Vector3 delta=Flat(activeBonus.Value-transform.position);
            if(delta.magnitude<3.5f || (Vector3.Dot(delta,transform.forward)<-8 && delta.magnitude>10))activeBonus=null;
        }
        bonusDistance=125;
        float travelled=0;
        for(int j=0;!activeBonus.HasValue && j<route.Length && travelled<125;j++)
        {
            int index=(nearest+j)%route.Length;
            if(j>0)travelled+=Flat(route[index]-route[(index-1+route.Length)%route.Length]).magnitude;
            int target=System.Array.IndexOf(bonusIndices,index);
            if(target>=0 && Flat(tactics.BonusTargets[target]-transform.position).magnitude>6 &&
                Vector3.Dot(tactics.BonusTargets[target]-transform.position,transform.forward)>0)
            {activeBonus=tactics.BonusTargets[target];break;}
        }
        if(activeBonus.HasValue)bonusDistance=Flat(activeBonus.Value-transform.position).magnitude;
        TargetingBonus=activeBonus.HasValue;
        bool curveBrake=NeedsCurveBrake(speed,nearest);
        if(curveBrake){pedal=0;drift=false;CurveBrakes++;if(Mathf.Abs(kart.DriftSide)>.1f)kart.stopDrift();}
        GatherHazards(speed);
        Assessment nominal=Assess(turn,speed,nearest,drift && Mathf.Abs(kart.DriftSide)>.1f);
        float chosen=turn;Assessment best=nominal;
        for(int i=0;i<=10;i++)
        {
            float candidate=-1+i*.2f;
            Assessment result=Assess(candidate,speed,nearest,false);
            // Preserve PPO's preference when equally safe and near the route.
            result.score+=.8f*(candidate-turn)*(candidate-turn);
            if(result.score<best.score){best=result;chosen=candidate;}
        }
        bool correct=nominal.score>best.score+2.5f;
        Decision="Conduite du modèle";
        if(correct)
        {
            Corrections++; if(nominal.danger>1)HazardAvoidances++;
            turn=chosen;drift=false;
            if(Mathf.Abs(kart.DriftSide)>.1f)kart.stopDrift();
            Decision=nominal.danger>1?"Évitement anticipé":"Correction de trajectoire";
        }
        if((correct?best:nominal).danger>8)
        {
            // Slow only when every tested arc is hazardous; never accelerate
            // through a wall just because a route point lies behind it.
            pedal=Mathf.Min(pedal,.2f);drift=false;Decision="Ralentissement de sécurité";
        }
        else if(curveBrake)Decision="Préparation du virage";
        else if(TargetingBonus && Decision=="Conduite du modèle")Decision="Approche rampe / accélérateur";
        SafeToAccelerate=!curveBrake && (correct?best:nominal).danger<1;
        if((correct?best:nominal).danger>8 && pedal<=.2f && kart.Boost_time>.05f)
        {
            // Player's turbo forces boost_speed even when the pedal is released.
            // Explicitly give up the remaining turbo when the exit is unsafe.
            kart.Boost_time=0;kart.Boost=false;BoostCuts++;
        }
        savedTurn=turn;savedPedal=pedal;savedDrift=drift;
        string output=KartRunSettings.Argument("duel-trace","");
        if(output!="")
        {
            if(trace==null)
            {
                trace=new System.IO.StreamWriter(output,true);if(trace.BaseStream.Length==0)
                    trace.WriteLine("trial,time,lap,cp,x,z,speed,steer,pedal,score,danger,correction,grass");
            }
            trace.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1:F2},{2},{3},{4:F2},{5:F2},{6:F2},{7:F3},{8:F3},{9:F2},{10:F2},{11},{12}",
                DuelBenchmark.Trial,Time.fixedTime,progress.CompletedLaps,progress.NextCheckpoint,
                transform.position.x,transform.position.z,speed,turn,pedal,nominal.score,nominal.danger,correct?1:0,KartEpisode.IsOnGrass(transform)?1:0));
        }
    }
    bool NeedsCurveBrake(float speed,int nearest)
    {
        float maximumYaw=kart.desired_rotate_strength*1.75f*.025f/Time.fixedDeltaTime*Mathf.Deg2Rad;
        for(float d=15;d<=Mathf.Clamp(speed*1.5f,65,180);d+=10)
        {
            Vector3 a=Target(nearest,Mathf.Max(0,d-20)),b=Target(nearest,d),c=Target(nearest,d+20);
            Vector3 first=Flat(b-a),second=Flat(c-b);
            float curvature=Vector3.Angle(first,second)*Mathf.Deg2Rad/Mathf.Max(1,(first.magnitude+second.magnitude)*.5f);
            float cornerSpeed=Mathf.Clamp(maximumYaw*.9f/Mathf.Max(.001f,curvature),cornerMinimum,kart.desiredMaxSpeed);
            // Coasting removes 1% of motor speed per physics tick. Anticipate
            // that real braking distance instead of waiting at the barrier.
            float allowed=cornerSpeed*Mathf.Exp(.5f*d/Mathf.Max(25,speed));
            if(speed>allowed+2)return true;
        }
        return false;
    }
    int Nearest(Vector3 point)
    {
        int result=0;float distance=float.PositiveInfinity;
        for(int i=0;i<route.Length;i++)
        {
            float d=Flat(route[i]-point).sqrMagnitude;
            if(d<distance){distance=d;result=i;}
        }
        return result;
    }
    Vector3 Target(int index,float distance)
    {
        Vector3 start=route[index];
        for(int j=1;j<route.Length;j++)
        {
            Vector3 end=route[(index+j)%route.Length];float length=Flat(end-start).magnitude;
            if(length>=distance)return Vector3.Lerp(start,end,distance/Mathf.Max(.01f,length));
            distance-=length;start=end;
        }
        return start;
    }
    Assessment Assess(float steering,float speed,int nearest,bool drifting)
    {
        Vector3 point=transform.position,forward=Flat(transform.forward).normalized;
        float strength=kart.desired_rotate_strength+(inventory.StarPowerUp?15:0);
        float yaw=strength*1.75f*.025f/Time.fixedDeltaTime*steering;
        if(drifting)yaw=strength*1.2f*.025f/Time.fixedDeltaTime*kart.DriftSide*
            (Mathf.Sign(steering)==Mathf.Sign(kart.DriftSide)?2.1f:.5f)*Mathf.Abs(steering);
        float cost=0,danger=0,goalError=float.PositiveInfinity;
        const float dt=.08f;
        for(int j=1;j<=9;j++)
        {
            Vector3 before=point;
            forward=Quaternion.AngleAxis(yaw*dt,Vector3.up)*forward;
            point+=forward*speed*dt;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            if(drifting)point-=right*kart.DriftSide*20*Mathf.Abs(steering)*dt;
            if(activeBonus.HasValue)
            {
                Vector3 goalSegment=Flat(point-before),toGoal=Flat(activeBonus.Value-before);
                float fraction=Mathf.Clamp01(Vector3.Dot(toGoal,goalSegment)/Mathf.Max(.001f,goalSegment.sqrMagnitude));
                goalError=Mathf.Min(goalError,(toGoal-goalSegment*fraction).sqrMagnitude);
            }
            float weight=1f-j*.045f;
            int closest=nearest;float error=float.PositiveInfinity;
            // Local ordered route window avoids jumping to a nearby hairpin.
            for(int k=-2;k<=20;k++)
            {
                int index=(nearest+k+route.Length)%route.Length;
                float d=Flat(point-route[index]).sqrMagnitude;
                if(d<error){error=d;closest=index;}
            }
            point.y=route[closest].y;point=OnSurface(point);
            cost+=Mathf.Min(error,900)*.025f*weight;
            if(!RoadAt(point))danger+=8*weight;
            if(!RoadAt(point+right*1.8f) || !RoadAt(point-right*1.8f))danger+=3*weight;
            Vector3 segment=point-before;segment.y=0;
            int count=Physics.SphereCastNonAlloc(before+Vector3.up*1.3f,1.3f,segment.normalized,hits,
                segment.magnitude,~0,QueryTriggerInteraction.Ignore);
            for(int h=0;h<count;h++)
            {
                var hit=hits[h];
                if(hit.distance<.05f || hit.transform.IsChildOf(transform) || Mathf.Abs(hit.normal.y)>.7f)continue;
                if(hit.collider.CompareTag("Ground") || hit.collider.CompareTag("Dirt") ||
                    hit.collider.CompareTag("TrickCollider") || hit.collider.CompareTag("GliderPanel"))continue;
                danger+=30*weight;break;
            }
            foreach(var hazard in hazards)
                if(Flat(point-hazard.position-hazard.velocity*(dt*j)).sqrMagnitude<
                    (hazard.radius+2)*(hazard.radius+2))danger+=20*weight;
        }
        if(activeBonus.HasValue && bonusDistance<speed*.72f)cost+=goalError*3;
        return new Assessment {score=cost+danger*12,danger=danger};
    }
    void GatherHazards(float speed)
    {
        hazards.Clear();
        foreach(var collider in Physics.OverlapSphere(transform.position,Mathf.Clamp(speed,45,140),~0,QueryTriggerInteraction.Collide))
        {
            if(!collider.enabled || collider.transform.IsChildOf(transform))continue;
            bool cow=collider.CompareTag("Cow") || collider.CompareTag("ChainChomp");
            var banana=collider.GetComponent<Banana>();
            var competitor=collider.GetComponentInParent<Player>();
            bool shell=collider.CompareTag("Shell");
            if(!cow && !banana && !competitor && !shell)continue;
            if(banana && !banana.CanHit(gameObject))continue;
            Vector3 position=collider.bounds.center;
            Vector3 velocity=Vector3.zero;
            if(previous.TryGetValue(collider,out var old))
            {
                float elapsed=Time.fixedTime-old.time;
                if(elapsed>0 && elapsed<.3f)velocity=Vector3.ClampMagnitude((position-old.position)/elapsed,30);
            }
            if((competitor || shell) && collider.attachedRigidbody)
                velocity=Vector3.ClampMagnitude(collider.attachedRigidbody.linearVelocity,200);
            previous[collider]=new MotionSample{position=position,time=Time.fixedTime};
            hazards.Add(new MovingHazard{position=position,velocity=velocity,
                radius=cow?Mathf.Min(6,Mathf.Max(collider.bounds.extents.x,collider.bounds.extents.z)):1.3f});
        }
    }
    static Vector3 Flat(Vector3 vector)=>Vector3.ProjectOnPlane(vector,Vector3.up);
    void OnDestroy(){trace?.Dispose();}
}
