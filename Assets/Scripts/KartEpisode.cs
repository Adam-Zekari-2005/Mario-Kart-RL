using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Keyboard learning environment. Scene reload gives a complete, reproducible reset.</summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(TrackProgress), typeof(Player))]
public sealed class KartEpisode : MonoBehaviour
{
    public event System.Action<float> RewardChanged;
    public event System.Action<KartEpisode> EpisodeFinished;
    public bool IsEnding => ending;
    [Min(0)] public int checkpointGoal;
    [Min(1)] public int targetLaps = 1;
    public float checkpointGoalBonus = 10f;
    [Min(0)] public float rewardPerMetre = 0.01f;
    public bool rewardProgressOnGrass = true;
    public float lapBonus = 100;
    public float failurePenalty = -10;
    [Min(1)] public float stuckSeconds = 15;
    [Min(1)] public float maximumSeconds = 300;
    [Min(0)] public float timePenaltyPerSecond = 0.2f;
    [Min(0)] public float grassPenaltyPerSecond = 1f;
    [Min(0)] public float collisionPenalty = 2f;
    // Learning only (--cow-penalty, 0 by default): extra cost when the obstacle is a cow.
    [Min(0)] public float cowPenalty = 0f;
    [Min(0)] public float minimumImpactSpeed = 2f;
    [Min(0)] public float collisionCooldown = 0.75f;
    [Min(0)] public float stationaryPenaltyPerSecond;
    [Min(0)] public float finishRankBonus = 100f;
    public int Collisions { get; private set; }
    public float GrassSeconds { get; private set; }
    public float CollisionCost { get; private set; }
    public float GrassCost { get; private set; }
    public float TimeCost { get; private set; }
    public float Score { get; private set; }
    public float LapBonusAwarded { get; private set; }
    public float ElapsedSeconds { get; private set; }
    public string LastReason { get; private set; }
    TrackProgress progress;
    OutOfBounds recovery;
    float bestProgress, furthestPhysicalProgress, noProgressTime;
    int rewardedLaps;
    bool ending;
    float nextCollisionTime;
    float stationaryTime;
    Vector3 stationaryAnchor;
    Player kart;
    Rigidbody body;
    ItemManager items;
    static string previousResult = "Aucun essai termine";
    static int episodeNumber;

    void Start()
    {
        progress = GetComponent<TrackProgress>();
        recovery = GetComponent<OutOfBounds>();
        kart = GetComponent<Player>();
        body = GetComponent<Rigidbody>();
        stationaryAnchor = body.position;
        items = GetComponent<ItemManager>();
        var assist = GetComponent<SoloPlayerAssist>();
        if (assist) assist.enabled = false;
        episodeNumber++;
    }

    void LateUpdate()
    {
        if (ending || !progress.IsReady || !RACE_MANAGER.RACE_STARTED) return;
        if (Input.GetKeyDown(KeyCode.F5)) { EndEpisode("recommence manuellement", false); return; }
        if (recovery && (recovery.FellInWater || recovery.outOfBounds || recovery.PlayerBeingMoved))
        { EndEpisode("sortie de piste", true); return; }
        progress.Sample();
        float physicalAdvance = Mathf.Max(0, progress.ProgressMetres - furthestPhysicalProgress);
        furthestPhysicalProgress = Mathf.Max(furthestPhysicalProgress, progress.ProgressMetres);
        // Missing the finish trigger must not pay extra distance for a fourth lap.
        // Keep legacy/partial-goal environments unchanged.
        float eligibleProgress = OriginalBotRace.Enabled && checkpointGoal == 0
            ? Mathf.Min(progress.ProgressMetres, progress.CircuitLength * targetLaps)
            : progress.ProgressMetres;
        float advance = Mathf.Max(0, eligibleProgress - bestProgress);
        bestProgress = Mathf.Max(bestProgress, eligibleProgress);
        float timeCost = timePenaltyPerSecond * Time.deltaTime;
        TimeCost += timeCost;
        bool onGrass = IsOnGrass();
        // Still consume the high-water progress on grass: returning to the road
        // must not pay for distance already covered off-road.
        AddScore((rewardProgressOnGrass || !onGrass ? advance * rewardPerMetre : 0) - timeCost);
        // Penalize persistent physical blockage, not the mandated item stun or launch.
        // Reward only: this never overrides the policy's steering or throttle.
        bool freeToDrive = ElapsedSeconds > 3 && kart.grounded && !kart.HitByBanana_ &&
            !kart.HitByShell_ && !kart.GLIDER_FLY && !kart.JUMP_PANEL && (!items || !items.isBullet);
        // A wall can repeatedly zero velocity between motor updates. Measure actual
        // displacement instead of trusting an instantaneous commanded velocity.
        bool moved = (body.position - stationaryAnchor).sqrMagnitude >= 4;
        stationaryTime = freeToDrive && !moved ? stationaryTime + Time.deltaTime : 0;
        if (!freeToDrive || moved) stationaryAnchor = body.position;
        if (stationaryTime > 1 && stationaryPenaltyPerSecond > 0)
            AddScore(-stationaryPenaltyPerSecond * Time.deltaTime);
        if (onGrass)
        {
            GrassSeconds += Time.deltaTime;
            float grassCost = grassPenaltyPerSecond * Time.deltaTime;
            GrassCost += grassCost;
            AddScore(-grassCost);
        }
        noProgressTime = physicalAdvance > 0.01f ? 0 : noProgressTime + Time.deltaTime;
        ElapsedSeconds += Time.deltaTime;
        if (progress.CompletedLaps > rewardedLaps)
        {
float lapReward = (progress.CompletedLaps - rewardedLaps) * lapBonus;
            LapBonusAwarded += lapReward;
            AddScore(lapReward);
            rewardedLaps = progress.CompletedLaps;
            if (progress.CompletedLaps >= targetLaps) EndEpisode("tour termine", false);
        }
        else if (checkpointGoal > 0 && progress.CheckpointsPassed >= checkpointGoal)
        {
            AddScore(checkpointGoalBonus);
            EndEpisode("objectif checkpoints atteint", false);
        }
        else if (noProgressTime >= stuckSeconds) EndEpisode("sans progression", true);
        else if (ElapsedSeconds >= maximumSeconds) EndEpisode("temps ecoule", true);
        else if (RACE_MANAGER.RACE_COMPLETED) EndEpisode("course terminee", false);
    }

    public void EndEpisode(string reason, bool failed)
    {
        if (ending) return;
        ending = true;
        if (failed) AddScore(failurePenalty);
        if (OriginalBotRace.Enabled && progress.CompletedLaps >= targetLaps)
        {
            var race=FindAnyObjectByType<RACE_MANAGER>();
            var lap=GetComponent<LapCounter>();lap.RecordFinish();
            AddScore(finishRankBonus*(race.lapCounters.Count-lap.endPosition)/Mathf.Max(1,race.lapCounters.Count-1));
        }
        LastReason = reason;
        previousResult = $"Essai {episodeNumber} : {reason} | score {Score:F2} | {ElapsedSeconds:F1} s | {progress.CheckpointsPassed} checkpoints | {progress.CompletedLaps} tour(s)\n" +
            $"Bonus tour : +{LapBonusAwarded:F2} | Chocs : {Collisions} (-{CollisionCost:F2}) | Gazon : {GrassSeconds:F1} s (-{GrassCost:F2}) | Temps : -{TimeCost:F2}";
        Debug.Log("[KartEpisode] " + previousResult, this);
        EpisodeFinished?.Invoke(this);
        if (KartRunSettings.StopRequested) return;
        // Reload all kart, item, physics, animation, race and checkpoint state together.
        RACE_MANAGER.RACE_STARTED = false;
        RACE_MANAGER.RACE_COMPLETED = false;
        RACE_MANAGER.raceFinishStuff = false;
        RACE_MANAGER.countDownTime = 0;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUI()
    {
        GUI.Box(new Rect(12, 175, 850, 165), "Environnement d'apprentissage - essai " + episodeNumber);
        GUI.Label(new Rect(24, 202, 825, 135),
            $"Score : {Score:F2} | Temps : {ElapsedSeconds:F1} s | Checkpoints : {(progress ? progress.CheckpointsPassed : 0)}" +
            (checkpointGoal > 0 ? $" / {checkpointGoal} (objectif partiel)\n" : "\n") +
            $"Progression maximale : {bestProgress:F1} unites | F5 : nouvel essai\n" +
            $"Chocs : {Collisions} (-{CollisionCost:F2}) | Gazon : {GrassSeconds:F1} s (-{GrassCost:F2}) | Temps : -{TimeCost:F2}\n" + previousResult);
    }

    public bool IsOnGrass() => IsOnGrass(transform);

    public static bool IsOnGrass(Transform transform)
    {
        // Use the closest surface under the kart, ignoring its own colliders and triggers.
        // No surface during a jump means no grass penalty.
        float nearest = float.PositiveInfinity;
        Collider surface = null;
        foreach (var hit in Physics.RaycastAll(transform.position + transform.up * 0.5f,
                     -transform.up, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
            nearest = hit.distance;
            surface = hit.collider;
        }
        return surface && surface.CompareTag("Dirt");
    }

    void OnCollisionEnter(Collision collision)
    {
        if (ending || !RACE_MANAGER.RACE_STARTED || RACE_MANAGER.RACE_COMPLETED || Time.time < nextCollisionTime) return;
        foreach (var contact in collision.contacts)
        {
            // Horizontal ground/landing contacts are not obstacle impacts. A wall may
            // share a mesh or tag with the road, so classify by contact normal.
            if (Mathf.Abs(Vector3.Dot(contact.normal, transform.up)) > 0.5f) continue;
            float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            if (impact < minimumImpactSpeed) continue;
            Collisions++;
            float cost = collisionPenalty + (collision.collider.CompareTag("Cow") ? cowPenalty : 0f);
            CollisionCost += cost;
            AddScore(-cost);
            nextCollisionTime = Time.time + collisionCooldown;
            break;
        }
    }

    public void AddScore(float delta)
    {
        Score += delta;
        RewardChanged?.Invoke(delta);
    }
}

