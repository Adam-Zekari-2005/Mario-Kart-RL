using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// Small race rules around PPO: inventory use, optional route bonuses and
// acceleration on clear straights. RivalTrajectoryPlanner checks PPO's actions.
public sealed class RivalRaceTactics : MonoBehaviour
{
    public Transform NavigationPath { get; private set; }
    public int PlannedBonuses { get; private set; }
    public int RampPasses { get; private set; }
    public int BoostPasses { get; private set; }
    public int CruiseRequests { get; private set; }
    public int TricksPerformed { get; private set; }
    public float SpeedMultiplier { get; private set; } = 1;
    // PPO motor multiplier (--duel-speed, 1.35 by default); the human gets the same one in played races.
    public static float ConfiguredSpeedMultiplier => float.TryParse(KartRunSettings.Argument("duel-speed", "1.35"),
        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
        out float multiplier) ? Mathf.Clamp(multiplier, 1, 1.5f) : 1.35f;
    public Vector3[] BonusTargets { get; private set; } = new Vector3[0];
    Player kart;
    ItemManager items;
    TrackProgress progress;
    Transform source;
    GameObject privateUI;
    float brakingHorizon;
    float nextRamp, nextBoost, nextGlide;
    public int GlidePasses { get; private set; }
    static float GlideBonus => float.TryParse(KartRunSettings.Argument("glide-bonus", "0"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out float bonus) ? Mathf.Clamp(bonus, 0, 200) : 0;
    bool waitingForBoost;
    public bool CanPerformTrick
    {
        get
        {
            if(!waitingForBoost)return true;
            if(Time.time>=nextBoost)return false;
            // This plate exits into a bend. An automatic trick must not add
            // another forced turbo on landing while the exit is already unsafe.
            var planner=GetComponent<RivalTrajectoryPlanner>();
            return KartRunSettings.Argument("duel-safe-boost-trick","1")=="0" || !planner || planner.SafeToAccelerate;
        }
    }
    static readonly float[] FrontAngles = { -12, 0, 12 };
    void Start()
    {
        if ((MooMooRival.LearningSession && !MooMooRival.ExpertTraining && !MooMooRival.PurePolicy) || KartRunSettings.Argument("duel-tactics", "1") == "0")
        { enabled = false; return; }
        kart = GetComponent<Player>();
        items = GetComponent<ItemManager>();
        progress = GetComponent<TrackProgress>();
        brakingHorizon = float.TryParse(KartRunSettings.Argument("duel-brake", "0.6"),
            System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,
            out float horizon) ? Mathf.Clamp(horizon,0,1.2f) : .6f;
        // Expert difficulty is an explicit rival-only speed advantage. It does
        // not alter the human's physics or claim that PPO learned a new skill.
        SpeedMultiplier = ConfiguredSpeedMultiplier;
        kart.desiredMaxSpeed *= SpeedMultiplier;
        kart.boost_speed *= SpeedMultiplier;
        kart.max_speed = kart.desiredMaxSpeed;
        Debug.Log($"RIVAL EXPERT SPEED: multiplier={SpeedMultiplier:F2}, normal={kart.desiredMaxSpeed:F1}, boost={kart.boost_speed:F1}");
        // The course uses a live scene banana as a spawn template. Protect the
        // rival's source from being destroyed by another projectile during a race.
        if (items.banana && items.banana.scene.IsValid())
        {
            var templates = new GameObject("Luigi inactive item templates");
            templates.transform.SetParent(transform, false);
            templates.SetActive(false);
            items.banana = Instantiate(items.banana, templates.transform);
        }
        if (!MooMooRival.LearningSession || MooMooRival.PurePolicy)
        {
            IsolateInventory();
            items.AutoUseItems = true;
        }
        if (MooMooRival.PurePolicy)
        {
            // The profile travels with the model; CLI overrides support comparisons.
            source=items.path; NavigationPath=KartPolicyProfile.Route(items.path);
            Debug.Log("PPO navigation="+(KartPolicyProfile.RoadRoute?"authored road":"item path")+
                "; decision period="+KartPolicyProfile.DecisionPeriod+"; policy-only driving");
        }
        else RebuildRoute();
    }
    public bool CanUseAutomaticItem(string item)
    {
        if (!enabled || KartRunSettings.Argument("duel-item-tactics", "1") == "0") return true;
        var driver = GetComponent<MooMooRival>();
        if (driver && driver.IsReversing) return false;
        bool banana = item == "Banana" || item == "TripleBananas";
        bool boost = item == "Mushroom" || item == "TripleMushroom" || item == "GoldenMushroom";
        bool ricochet = item == "GreenShell" || item == "TripleGreenShells";
        if (boost || ricochet)
        {
            var planner=GetComponent<RivalTrajectoryPlanner>();
            if (boost && planner && !planner.SafeToAccelerate) return false;
            if (kart.REALCURRENTSPEED<35 || kart.GLIDER_FLY || kart.JUMP_PANEL || WallThreat(1)) return false;
            Vector3 forwardGuide=KartAgent.PathDirection(transform.position,kart.REALCURRENTSPEED,NavigationPath,progress.TrackDirection);
            return Vector3.Dot(transform.forward,forwardGuide)>.93f;
        }
        if (!banana && item != "Bobomb-Hold") return true;
        if (item == "Banana" && !items.CurrentTrailingItem) return true; // hold defensively
        if (!kart.grounded || kart.GLIDER_FLY || kart.JUMP_PANEL || kart.REALCURRENTSPEED < 25 ||
            KartEpisode.IsOnGrass(transform)) return false;
        Vector3 guide = KartAgent.PathDirection(transform.position,kart.REALCURRENTSPEED,NavigationPath,progress.TrackDirection);
        if (Mathf.Abs(kart.DriftSide) > .1f || Vector3.Dot(transform.forward,guide) < .97f ||
            KartAgent.RoadAhead(kart,25,0)!=1 || KartAgent.RoadAhead(kart,25,-3)!=1 || KartAgent.RoadAhead(kart,25,3)!=1) return false;
        // No blind last-lap drop: measured on build22, Luigi ran over most of those bananas within 3 s.
        // A trailing banana still guards against shells; drop it only on a close pursuer.
        foreach (var competitor in Object.FindAnyObjectByType<RACE_MANAGER>().lapCounters)
        {
            if (!competitor || competitor.gameObject == gameObject) continue;
            Vector3 local = transform.InverseTransformPoint(competitor.transform.position);
            var competitorBody = competitor.GetComponent<Rigidbody>();
            if (local.z < -10 && local.z > -45 && Mathf.Abs(local.x) < 6 && competitorBody &&
                Vector3.Dot(competitorBody.linearVelocity,transform.forward) > 20) return true;
        }
        return false; // keep a defensive item rather than seed our next lap
    }
    void Update()
    {
        if (MooMooRival.PurePolicy) return;
        if (items.path != source) RebuildRoute();
        if (RACE_MANAGER.RACE_STARTED && !RACE_MANAGER.RACE_COMPLETED && kart.enabled && kart.TryPerformTrick()) TricksPerformed++;
    }
    void IsolateInventory()
    {
        var original = items.ItemUI;
        privateUI = Instantiate(original, original.transform.parent);
        privateUI.name = "Luigi inventory (private)";
        var visibility = privateUI.GetComponent<CanvasGroup>();
        if (!visibility) visibility = privateUI.AddComponent<CanvasGroup>();
        visibility.alpha = 0; visibility.interactable = visibility.blocksRaycasts = false;
        var oldImages = original.GetComponentsInChildren<Image>(true);
        var newImages = privateUI.GetComponentsInChildren<Image>(true);
        int imageIndex = System.Array.IndexOf(oldImages, items.your_item);
        if (imageIndex < 0) throw new System.InvalidOperationException("The rival inventory image must belong to its UI.");
        items.your_item = newImages[imageIndex];
        var oldAudio = original.GetComponentsInChildren<AudioSource>(true);
        var newAudio = privateUI.GetComponentsInChildren<AudioSource>(true);
        int select = System.Array.IndexOf(oldAudio, items.PlaySelectsound);
        int selected = System.Array.IndexOf(oldAudio, items.Selected);
        if (select >= 0) items.PlaySelectsound = newAudio[select];
        if (selected >= 0) items.Selected = newAudio[selected];
        items.ItemUI = privateUI;
        // Include visible Luigi in star/bullet visuals; never re-enable hidden Mario.
        items.playerRenderers = items.playerRenderers.Where(r => r && r.enabled && r.gameObject.activeInHierarchy)
            .Concat(GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled)).Distinct().ToArray();
        items.normalMaterials = items.playerRenderers.Select(r => r.sharedMaterial).ToArray();
    }
    struct Bonus { public float arc; public Vector3 offset,center; public List<Vector3> detour; public float entry,exit; }
    void RebuildRoute()
    {
        source = items.path;
        if (!source || source.childCount < 3) return;
        if (NavigationPath) Destroy(NavigationPath.gameObject);
        int n = source.childCount;
        var points = Enumerable.Range(0, n).Select(i => source.GetChild(i).position).ToArray();
        var authored = (Vector3[])points.Clone();
        // The early right bend is taken a little wider, only where road exists.
        if (KartRunSettings.Argument("duel-start-line", "1") != "0")
            for (int i = 3; i <= Mathf.Min(19, n - 2); i++)
            {
                if (i > 7 && i < 16) continue;
                Vector3 before = Vector3.ProjectOnPlane(authored[i]-authored[i-1],Vector3.up).normalized;
                Vector3 after = Vector3.ProjectOnPlane(authored[i+1]-authored[i],Vector3.up).normalized;
                Vector3 outward = (before-after).normalized;
                // The first grass incursion measured near checkpoint 8 is
                // the next right bend (nodes 16-19), not the initial grid.
                for (float margin = i >= 16 ? 3 : 2; margin >= 1; margin--)
                {
                    Vector3 candidate = authored[i] + outward * margin;
                    if (!RoadAt(candidate)) continue;
                    points[i] = candidate; break;
                }
            }
        var arcs = new float[n + 1];
        for (int i = 0; i < n; i++) arcs[i+1] = arcs[i] + Vector3.Distance(points[i], points[(i+1)%n]);
        float length = arcs[n];
        var bonuses = new List<Bonus>();
        if (KartRunSettings.Argument("duel-route-bonuses", "1") != "0")
            foreach (var feature in FindObjectsByType<Collider>(FindObjectsSortMode.None)
                .OrderByDescending(c=>c.CompareTag("GliderPanel")))
            {
                if (!feature.isTrigger || (!feature.CompareTag("TrickCollider") && !feature.CompareTag("GliderPanel"))) continue;
                if (Mathf.Max(feature.bounds.size.x, feature.bounds.size.z) > 60) continue;
                Vector3 center = feature.bounds.center;
                float closest = float.PositiveInfinity, arc = 0;
                Vector3 projection = center;
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = points[i], ab = points[(i+1)%n] - a;
                    Vector3 flat = Vector3.ProjectOnPlane(ab, Vector3.up);
                    float t = Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(center-a,Vector3.up),flat) / Mathf.Max(flat.sqrMagnitude,.001f));
                    Vector3 p = a + t * ab;
                    float distance = Vector3.ProjectOnPlane(center-p,Vector3.up).sqrMagnitude;
                    if (distance < closest) { closest=distance; projection=p; arc=arcs[i]+t*ab.magnitude; }
                }
                if (closest > 40*40 || bonuses.Any(b => Mathf.Abs(b.arc-arc) < 12)) continue;
                Vector3 offset = Vector3.ProjectOnPlane(center-projection, Vector3.up);
                bool safe = true;
                // Do not lure the kart across grass to reach a tempting bonus.
                for (float d=-90; d<=90; d+=4)
                {
                    float weight = Mathf.SmoothStep(0,1,1-Mathf.Abs(d)/90);
                    if (!RoadAt(At(arc+d,points,arcs) + offset*weight)) { safe=false; break; }
                }
                if (safe) bonuses.Add(new Bonus { arc=arc, offset=offset,center=center });
                else if(arc>110 && arc+110<length)
                {
                    var planner=GetComponent<RivalTrajectoryPlanner>();
                    if(!planner)continue;
                    Vector3 start=At(arc-110,points,arcs),end=At(arc+110,points,arcs);
                    var approach=RivalBonusRoute.Find(start,center,planner);
                    var departure=RivalBonusRoute.Find(center,end,planner);
                    if(approach!=null && departure!=null)
                    {
                        approach.AddRange(departure.Skip(1));
                        bonuses.Add(new Bonus{arc=arc,detour=approach,entry=arc-110,exit=arc+110,center=center});
                    }
                }
            }
        PlannedBonuses = bonuses.Count;
        BonusTargets=bonuses.Select(b=>b.center).ToArray();
        NavigationPath = new GameObject("Luigi race route").transform;
        NavigationPath.gameObject.hideFlags = HideFlags.HideInHierarchy;
        for (float s=0; s<length; s+=5)
        {
            var detour=bonuses.FirstOrDefault(b=>b.detour!=null && s>=b.entry && s<b.exit);
            if(detour.detour!=null)
            {
                for(int j=0;j<detour.detour.Count-1;j++)
                {
                    Vector3 a=detour.detour[j],b=detour.detour[j+1];
                    int count=Mathf.CeilToInt(Vector3.Distance(a,b)/4);
                    for(int k=0;k<count;k++)AddRoutePoint(Vector3.Lerp(a,b,k/(float)count));
                }
                AddRoutePoint(detour.detour[detour.detour.Count-1]);s=detour.exit;continue;
            }
            Vector3 point = At(s,points,arcs);
            foreach (var bonus in bonuses)
            {
                if(bonus.detour!=null)continue;
                float delta = Mathf.Abs(s-bonus.arc);
                delta = Mathf.Min(delta,length-delta);
                if (delta < 90) point += bonus.offset * Mathf.SmoothStep(0,1,1-delta/90);
            }
            AddRoutePoint(point);
        }
        Debug.Log($"RIVAL RACE ROUTE: {PlannedBonuses} reachable bonuses; early bend adjusted.");
    }
    void AddRoutePoint(Vector3 point)
    {
        var node=new GameObject("Route point").transform;
        node.SetParent(NavigationPath,false);node.position=point;
    }
    static Vector3 At(float arc, Vector3[] points, float[] arcs)
    {
        arc = Mathf.Repeat(arc,arcs[arcs.Length-1]);
        for (int i=0;i<points.Length;i++)
            if (arc <= arcs[i+1]) return Vector3.Lerp(points[i],points[(i+1)%points.Length],
                (arc-arcs[i])/Mathf.Max(.001f,arcs[i+1]-arcs[i]));
        return points[0];
    }
    bool RoadAt(Vector3 point)
    {
        float nearest=float.PositiveInfinity; bool road=false;
        foreach (var hit in Physics.RaycastAll(point+Vector3.up*15,Vector3.down,35,kart.mask,QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.normal.y<.4f || hit.distance>=nearest) continue;
            if (!hit.collider.CompareTag("Ground") && !hit.collider.CompareTag("Dirt") &&
                !hit.collider.CompareTag("TrickCollider") && !hit.collider.CompareTag("GliderPanel")) continue;
            nearest=hit.distance; road=!hit.collider.CompareTag("Dirt");
        }
        return road;
    }
    bool WallThreat(float horizon)
    {
        float speed=Mathf.Max(0,kart.REALCURRENTSPEED);
        if(speed<35)return false;
        foreach(var hit in Physics.SphereCastAll(transform.position+transform.up,.7f,transform.forward,
            Mathf.Clamp(speed*horizon,10,110),~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(transform) && hit.distance>.1f &&
                (hit.collider.CompareTag("fence") || hit.collider.name.Contains("kanban")) &&
                Mathf.Abs(Vector3.Dot(hit.normal,transform.up))<.5f) return true;
        return false;
    }
    public float AdjustThrottle(float requested)
    {
        bool pace = KartRunSettings.Argument("duel-pace", "1") != "0";
        if (!enabled || !kart || (!pace && (requested < .3f || Mathf.Abs(kart.DriftSide) > .1f)) ||
            !kart.grounded || kart.GLIDER_FLY || kart.JUMP_PANEL ||
            kart.HitByBanana_ || kart.HitByShell_ || KartEpisode.IsOnGrass(transform)) return requested;
        if (brakingHorizon>0 && WallThreat(brakingHorizon)) return Mathf.Min(requested,.1f);
        float floor = float.TryParse(KartRunSettings.Argument("duel-cruise", pace ? "1" : "0.85"),System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out float value) ? Mathf.Clamp01(value) : .85f;
        Vector3 guide=KartAgent.PathDirection(transform.position,GetComponent<Rigidbody>().linearVelocity.magnitude,NavigationPath,progress.TrackDirection);
        if (Vector3.Dot(transform.forward,guide)<(pace ? .95f : .98f) || KartAgent.RoadAhead(kart,18,0)!=1 ||
            KartAgent.RoadAhead(kart,18,-3)!=1 || KartAgent.RoadAhead(kart,18,3)!=1) return requested;
        // A low policy pedal is safe to override only while both the near and
        // farther corridor stay on road. Sharp bends and hazards keep PPO's pedal.
        if (pace && (KartAgent.RoadAhead(kart,30,0)!=1 || KartAgent.RoadAhead(kart,30,-3)!=1 ||
            KartAgent.RoadAhead(kart,30,3)!=1)) return requested;
        foreach (float angle in FrontAngles)
            foreach (var hit in Physics.RaycastAll(transform.position+transform.up,Quaternion.AngleAxis(angle,transform.up)*transform.forward,35,~0,QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && Mathf.Abs(Vector3.Dot(hit.normal,transform.up))<.7f) return requested;
        if (requested < floor) CruiseRequests++;
        return Mathf.Max(requested,floor);
    }
    void OnTriggerEnter(Collider other)
    {
        RecordBonus(other);
        if(other.CompareTag("TrickCollider"))
        {
            // The blue ramp's tall trick volume starts before the thin boost
            // plate. Jumping on entry can skip the plate entirely.
            waitingForBoost=false;
            foreach(var panel in Physics.OverlapSphere(other.bounds.center,7,~0,QueryTriggerInteraction.Collide))
                if(panel.isTrigger && panel.CompareTag("GliderPanel") &&
                    Mathf.Max(panel.bounds.size.x,panel.bounds.size.z)<60)waitingForBoost=true;
        }
    }
    void OnTriggerExit(Collider other){if(other.CompareTag("TrickCollider"))waitingForBoost=false;}
    void OnCollisionEnter(Collision collision) => RecordBonus(collision.collider);
    void RecordBonus(Collider other)
    {
        if (!RACE_MANAGER.RACE_STARTED) return;
        if (other.CompareTag("TrickCollider") && Time.time>nextRamp) { RampPasses++; nextRamp=Time.time+3; }
        if (other.CompareTag("GliderPanelFly") && other.name != "GlidingTriggers" && Time.time>nextGlide)
        {
            GlidePasses++; nextGlide=Time.time+5;
            Debug.Log($"PPO GLIDE {GlidePasses} lap={GetComponent<TrackProgress>().CompletedLaps + 1}");
            // Learning only (--glide-bonus, 0 by default): reward reaching the blue glider launch.
            var episode = GetComponent<KartEpisode>();
            if (MooMooRival.LearningSession && episode && episode.enabled && GlideBonus > 0) episode.AddScore(GlideBonus);
        }
        if (other.CompareTag("GliderPanel") && Mathf.Max(other.bounds.size.x,other.bounds.size.z)<60 && Time.time>nextBoost)
        { BoostPasses++; nextBoost=Time.time+3; }
    }
    void OnDestroy()
    {
        // A pure policy observes a path owned by the scene; only destroy our own route.
        if (NavigationPath && !MooMooRival.PurePolicy) Destroy(NavigationPath.gameObject);
        if (privateUI) Destroy(privateUI);
    }
}
