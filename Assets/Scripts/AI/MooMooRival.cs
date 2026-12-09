using Unity.InferenceEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Player), typeof(TrackProgress))]
public sealed class MooMooRival : Agent
{
    const string RaceScene = "Assets/Scenes/MooMooMeadows.unity";
    Player kart;
    TrackProgress progress;
    Rigidbody body;
    LapCounter laps;
    int step, raceLaps;
    int decisionPeriod = 5;
    Vector3 safePosition;
    Quaternion safeRotation;
    float offTrackTime;
    float finishCoastTime;
    bool finishRecorded, victoryLap;
    Vector3 finishVelocity;
    DontGoThroughThings sweep;
    KartEpisode learningEpisode;
    float stuckTime, furthestProgress;
    Vector3 motionAnchor;
    float stillTime, reverseRemaining, nextReverse;
    float reverseSide;
    bool reversedSinceProgress;
    public int ReverseRecoveries { get; private set; }
    public bool IsReversing => reverseRemaining > 0;
    public int RecoveryCount { get; private set; }
    public static bool LearningSession => KartRunSettings.Argument("kart-track", "moo") == "duel" &&
        (KartRunSettings.Mode == "train" || KartRunSettings.Mode == "evaluate");
    // The PPO drives alone in every mode. The old driving aids (trajectory planner,
    // pedal floor, reverse, teleport) are only an explicit opt-in used to reproduce
    // archived experiments; no game menu enables them.
    public static bool PurePolicy => KartRunSettings.Argument("legacy-assists", "0") != "1" || OriginalBotRace.Enabled;
    public static bool ExpertTraining => LearningSession && KartRunSettings.Argument("duel-expert-train", "0") == "1";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // The circuit uses a live scene banana as the spawn template of every racer.
    // Copy it before spawning anyone: once a kart ran over it, banana throws failed.
    static void ProtectBananaTemplate(ItemManager items)
    {
        if (!items || !items.banana || !items.banana.scene.IsValid()) return;
        var templates = new GameObject("Inactive item templates");
        templates.SetActive(false);
        items.banana = Instantiate(items.banana, templates.transform);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != RaceScene) return;
        if(OriginalBotRace.Enabled) UnityEngine.Random.InitState(KartRunSettings.BaseSeed+(MixedRaceEvaluation.Enabled?MixedRaceEvaluation.Trial:KartRunSettings.Episodes));
        var human = GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
        // Reward collection and episode resets belong to the separate training scenes.
        var humanEpisode = human.GetComponent<KartEpisode>();
        if (humanEpisode) { humanEpisode.enabled = false; Destroy(humanEpisode); }
        var model = KartPolicyProfile.Model;
        if (!model) { Debug.LogError("Modèle du rival introuvable : Resources/Kart.onnx"); return; }

        var roster = Resources.Load<RaceRoster>("RaceRoster");
        if (!roster || roster.drivers.Length != 7 || roster.gridSlots.Length != 7)
        { Debug.LogError("RaceRoster must contain seven distinct rivals and grid positions."); return; }
        // Game menu on Moo Moo Meadows = 1V1 against the PPO; --race-opponents=7 for a full PPO grid.
        int count = 1;
        if (int.TryParse(KartRunSettings.Argument("race-opponents", "1"), out int requested))
            count = Mathf.Clamp(requested, 1, 7);
        // Preserve the colleague's single-agent training/evaluation environment.
        if (LearningSession || KartRunSettings.Argument("duel-test", "0") == "1") count = 1;
        if (OriginalBotRace.Enabled) count = 1;
        if (PurePolicy) ProtectBananaTemplate(human.GetComponent<ItemManager>());
        for (int i = 0; i < count; i++) SpawnRival(human, model, roster.drivers[i], roster.gridSlots[i]);
        if (OriginalBotRace.Enabled) OriginalBotRace.Spawn(human, roster);
        // Same launch rule as in training, for the human too, in every PPO race.
        else if (PurePolicy && !LearningSession)
            foreach (var racer in Object.FindAnyObjectByType<RACE_MANAGER>().lapCounters)
                if (!racer.GetComponent<FairRaceStart>()) racer.gameObject.AddComponent<FairRaceStart>();
        // Played races (1V1 and with the six bots, not learning or measurements): the human gets the PPO motor.
        // Applied after OriginalBotRace.Spawn, because the bots are clones of the human kart (their motor comes from --bots-motor).
        // Equal motors by default (x1.35 like the PPO); --human-motor=1.15 gives the PPO a motor advantage.
        if (!LearningSession && !MixedRaceEvaluation.Enabled && KartRunSettings.Argument("duel-test", "0") != "1")
        {
            float motor = float.TryParse(KartRunSettings.Argument("human-motor", "1.35"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float humanMotor) ? Mathf.Clamp(humanMotor, 1, 1.5f) : 1.35f;
            human.desiredMaxSpeed *= motor;
            human.boost_speed *= motor;
            human.max_speed = human.desiredMaxSpeed;
            Debug.Log($"HUMAN MOTOR: multiplier={motor:F2} (PPO {RivalRaceTactics.ConfiguredSpeedMultiplier:F2}), bots={OriginalBotRace.Enabled}, normal={human.desiredMaxSpeed:F1}, boost={human.boost_speed:F1}");
        }
    }

    static float RewardOption(string name, float fallback, float maximum) =>
        float.TryParse(KartRunSettings.Argument(name, fallback.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out float value) ? Mathf.Clamp(value, 0, maximum) : fallback;

    static void SpawnRival(Player human, ModelAsset model, DuelDriverAppearance appearance, Vector3 gridPosition)
    {
        var grid = GameObject.Find("gate_WhiteLine18__mm_StartGrad").transform;
        var slot = grid.TransformPoint(gridPosition) - human.transform.forward * 1.9f;
        slot.y = human.transform.position.y;
        var rival = Instantiate(human, slot, human.transform.rotation);
        rival.name = appearance.driverName + " - rival PPO";
        rival.tag = "Untagged";
        var episode = rival.GetComponent<KartEpisode>();
        if (LearningSession)
        {
            if (!episode) episode = rival.gameObject.AddComponent<KartEpisode>();
            episode.enabled = true;
            episode.targetLaps = 3;
            episode.checkpointGoal = 0;
            episode.rewardPerMetre = .05f;
            episode.collisionPenalty = ExpertTraining ? 6f : 2f;
            episode.grassPenaltyPerSecond = ExpertTraining ? 2f : 1f;
            episode.rewardProgressOnGrass = false;
            episode.timePenaltyPerSecond = ExpertTraining ? .2f : .05f;
            episode.failurePenalty = ExpertTraining ? -20 : -5;
            episode.stuckSeconds = 6;
            episode.maximumSeconds = OriginalBotRace.Enabled ? 300 : 180;
            if (OriginalBotRace.Enabled)
            {
                // Opt-in learning experiments: --time-penalty (0.5/s) and --stationary-penalty (2/s by default).
                episode.timePenaltyPerSecond = RewardOption("time-penalty", .5f, 5);
                // Opt-in learning experiment (--collision-penalty); 4 by default.
                episode.collisionPenalty = float.TryParse(KartRunSettings.Argument("collision-penalty", "4"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                    out float penalty) ? Mathf.Clamp(penalty, 0, 30) : 4f;
                // Opt-in learning experiment (--rank-bonus): finish bonus for 1st place, 100 by default.
                episode.finishRankBonus = float.TryParse(KartRunSettings.Argument("rank-bonus", "100"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                    out float bonus) ? Mathf.Clamp(bonus, 0, 1000) : 100f;
                episode.grassPenaltyPerSecond = 1f;
                episode.stationaryPenaltyPerSecond = RewardOption("stationary-penalty", 2f, 30);
                episode.cowPenalty = RewardOption("cow-penalty", 0f, 100);
                episode.failurePenalty = -20;
                episode.stuckSeconds = 12;
            }
            rival.gameObject.AddComponent<KartRunRecorder>();
            rival.gameObject.AddComponent<KartLearningProfile>();
            // Train the actual opponent from its own grid position, including
            // small variations; half of the episodes keep the exact race start.
            if (KartRunSettings.Mode == "train" && UnityEngine.Random.value < .5f)
            {
                rival.transform.position += rival.transform.right * UnityEngine.Random.Range(-2f, 2f);
                rival.transform.Rotate(0, UnityEngine.Random.Range(-8f, 8f), 0);
            }
        }
        else if (episode) { episode.enabled = false; Destroy(episode); }
        var assist = rival.GetComponent<SoloPlayerAssist>();
        if (assist) assist.enabled = false;
        foreach (var camera in rival.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
        foreach (var listener in rival.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
        appearance.Apply(rival);
        rival.gameObject.AddComponent<RivalRaceTactics>();
        if (!PurePolicy) rival.gameObject.AddComponent<RivalTrajectoryPlanner>();
        Physics.SyncTransforms();
        var parameters = rival.gameObject.AddComponent<BehaviorParameters>();
        parameters.BehaviorName = "Kart";
        parameters.BrainParameters.VectorObservationSize = KartAgent.ObservationCount;
        parameters.BrainParameters.ActionSpec = new ActionSpec(2, new[] { 2 });
        parameters.Model = LearningSession ? null : model;
        parameters.InferenceDevice = InferenceDevice.Burst;
        parameters.DeterministicInference = true;
        parameters.BehaviorType = LearningSession ? BehaviorType.Default : BehaviorType.InferenceOnly;
        rival.gameObject.AddComponent<MooMooRival>();
        var race = Object.FindAnyObjectByType<RACE_MANAGER>();
        race.lapCounters.Add(rival.GetComponent<LapCounter>());
    }

    public override void Initialize()
    {
        if (PurePolicy) decisionPeriod = KartPolicyProfile.DecisionPeriod;
        kart = GetComponent<Player>();
        progress = GetComponent<TrackProgress>();
        body = GetComponent<Rigidbody>();
        laps = GetComponent<LapCounter>();
        raceLaps = Object.FindAnyObjectByType<RACE_MANAGER>().MAXLAPS;
        kart.Controls.SetAutonomous(true);
        safePosition = body.position;
        safeRotation = body.rotation;
        motionAnchor = body.position;
        sweep = GetComponent<DontGoThroughThings>();
        if (LearningSession)
        {
            learningEpisode = GetComponent<KartEpisode>();
            learningEpisode.RewardChanged += Reward;
            learningEpisode.EpisodeFinished += FinishLearning;
        }
    }

    void Reward(float value) => AddReward(value);
    void FinishLearning(KartEpisode result)
    {
        kart.Controls.SetRaceActions(0, 0, false);
        Academy.Instance.StatsRecorder.Add("Duel/Laps", progress.CompletedLaps);
        Academy.Instance.StatsRecorder.Add("Duel/Checkpoints", progress.CheckpointsPassed);
        var tactics = GetComponent<RivalRaceTactics>();
        if (tactics) Academy.Instance.StatsRecorder.Add("Duel/Glides", tactics.GlidePasses);
        enabled = false;
    }
    protected override void OnDisable()
    {
        if (learningEpisode)
        {
            learningEpisode.RewardChanged -= Reward;
            learningEpisode.EpisodeFinished -= FinishLearning;
        }
        base.OnDisable();
    }

    void FixedUpdate()
    {
        if (!progress.IsReady || !RACE_MANAGER.RACE_STARTED) return;
        progress.Sample();
        if (progress.ProgressMetres > furthestProgress + .1f)
        { furthestProgress = progress.ProgressMetres; stuckTime = 0; reversedSinceProgress = false; }
        else stuckTime += Time.fixedDeltaTime;
        if ((body.position-motionAnchor).sqrMagnitude > 1)
        { motionAnchor = body.position; stillTime = 0; }
        else stillTime += Time.fixedDeltaTime;
        if (kart.HitByBanana_ || kart.HitByShell_)
        { stillTime = 0; motionAnchor = body.position; nextReverse = Time.time + 1.5f; }
        if (LearningSession && !Academy.Instance.IsCommunicatorOn)
        {
            Debug.LogError("Duel learning requires the Python trainer.");
            Application.Quit(2);
            return;
        }
        // Played races: no freeze after the line. Luigi keeps driving with the PPO (items off) while the
        // human races; once the human finishes, the game's own victory-lap autopilot drives him like the human.
        bool played = !MixedRaceEvaluation.Enabled && KartRunSettings.Argument("duel-test", "0") != "1";
        if (!LearningSession && played && kart.RaceEndPath && (progress.CompletedLaps >= raceLaps || RACE_MANAGER.RACE_COMPLETED))
        {
            if (progress.CompletedLaps >= raceLaps && !finishRecorded)
            {
                laps.RecordFinish(); finishRecorded = true;
                GetComponent<ItemManager>().AutoUseItems = false;
                Debug.Log("PPO FINISHED: keeps driving after the line");
            }
            if (RACE_MANAGER.RACE_COMPLETED && !victoryLap)
            {
                victoryLap = true;
                GetComponent<ItemManager>().AutoUseItems = false;
                kart.Controls.SetRaceActions(0, 0, false);
                kart.stopDrift();
                int nearest = 0; float best = float.MaxValue;
                for (int i = 0; i < kart.RaceEndPath.childCount; i++)
                {
                    float d = (kart.RaceEndPath.GetChild(i).position - body.position).sqrMagnitude;
                    if (d < best) { best = d; nearest = i; }
                }
                kart.currentWayPoint = (nearest + 1) % kart.RaceEndPath.childCount;
                Debug.Log($"PPO VICTORY LAP: game autopilot from node {kart.currentWayPoint}");
            }
            // Before the human finishes, the PPO keeps choosing its actions after its own line.
            if (!RACE_MANAGER.RACE_COMPLETED)
            {
                if (step++ % decisionPeriod == 0) RequestDecision();
                else RequestAction();
            }
            return;
        }
        if (!LearningSession && (progress.CompletedLaps >= raceLaps || RACE_MANAGER.RACE_COMPLETED))
        {
            if (progress.CompletedLaps >= raceLaps) laps.RecordFinish();
            if (finishCoastTime == 0)
            {
                finishVelocity = body.linearVelocity;
                kart.Controls.SetRaceActions(0, 0, false);
                GetComponent<ItemManager>().AutoUseItems = false;
                kart.stopDrift();
                kart.enabled = false;
            }
            // Continue beyond the finish line while braking.
            finishCoastTime += Time.fixedDeltaTime;
            var velocity = finishVelocity * Mathf.Clamp01(1 - finishCoastTime / 1.5f);
            velocity.y = body.linearVelocity.y;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.zero;
            if (finishCoastTime >= 1.5f)
            {
                body.linearVelocity = Vector3.zero;
                body.isKinematic = true;
                foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
                enabled = false;
            }
            return;
        }
        if (!LearningSession && !PurePolicy && HandleReverseRecovery()) return;
        if (kart.GLIDER_FLY || kart.JUMP_PANEL || GetComponent<ItemManager>().isBullet)
        {
            offTrackTime = 0;
        }
        else if (Physics.Raycast(body.position + Vector3.up * 0.5f, Vector3.down, out var ground, 4f,
            kart.mask, QueryTriggerInteraction.Ignore) && ground.normal.y > 0.4f)
        {
            offTrackTime = 0;
            Vector3 toCheckpoint = laps.checkpoints.GetChild(progress.NextCheckpoint).position - body.position;
            if (ground.collider.CompareTag("Ground") && progress.ForwardSpeed > 1 && step % 25 == 0 &&
                stuckTime < .2f && Vector3.Dot(toCheckpoint, progress.TrackDirection) > 3 &&
                Vector3.Dot(transform.forward, progress.TrackDirection) > .4f)
            {
                safePosition = ground.point + Vector3.up * 0.7f;
                safeRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, ground.normal).normalized, ground.normal);
            }
        }
        else if (KartEpisode.IsOnGrass(transform))
        {
            offTrackTime = 0;
        }
        else if ((offTrackTime += Time.fixedDeltaTime) > 2.5f)
        {
            if (learningEpisode) { learningEpisode.EndEpisode("sortie piste", true); return; }
            if (!PurePolicy && KartRunSettings.Argument("duel-rescue", "1") != "0") Recover();
        }
        // A collision on the grass or against a wall must not freeze the rival
        // for the rest of the race. This is explicit recovery, not a learned action.
        if (!PurePolicy && !learningEpisode && stuckTime > 8 && KartRunSettings.Argument("duel-rescue", "1") != "0") Recover();
        if (step++ % decisionPeriod == 0) RequestDecision();
        else RequestAction();
    }

    bool HandleReverseRecovery()
    {
        if (reverseRemaining > 0)
        {
            reverseRemaining -= Time.fixedDeltaTime;
            kart.Controls.SetRaceActions(-reverseSide, -.55f, false);
            if (reverseRemaining <= 0)
            {
                // End the bounded manoeuvre inside the checked rear corridor;
                // otherwise the arcade motor keeps rolling backwards for seconds.
                kart.currentspeed = 0;
                body.linearVelocity -= Vector3.Project(body.linearVelocity,transform.forward);
                kart.Controls.SetRaceActions(0, 0, false);
                stillTime = 0;
                motionAnchor = body.position;
            }
            return true;
        }
        if (KartRunSettings.Argument("duel-unstick", "1") == "0" || Time.time < nextReverse || reversedSinceProgress ||
            stuckTime < 1.2f || stillTime < 1 || !kart.grounded || kart.GLIDER_FLY || kart.JUMP_PANEL ||
            kart.HitByBanana_ || kart.HitByShell_ || GetComponent<ItemManager>().isBullet) return false;
        // Reverse only into a verified road corridor, without a wall behind.
        if (KartAgent.RoadAhead(kart,-4,0)!=1 || KartAgent.RoadAhead(kart,-8,0)!=1) return false;
        foreach (var obstacle in Physics.OverlapSphere(body.position-transform.forward*2+transform.up,.7f,~0,QueryTriggerInteraction.Ignore))
            if (!obstacle.transform.IsChildOf(transform)) return false;
        foreach (var hit in Physics.SphereCastAll(body.position+transform.up,.8f,-transform.forward,9,~0,QueryTriggerInteraction.Ignore))
            if (hit.distance>.1f && !hit.transform.IsChildOf(transform) && Mathf.Abs(Vector3.Dot(hit.normal,transform.up))<.5f) return false;
        Vector3 guide = KartAgent.PathDirection(body.position,30,GetComponent<RivalRaceTactics>().NavigationPath,progress.TrackDirection);
        reverseSide = Mathf.Sign(Vector3.Dot(guide,transform.right));
        if(KartAgent.RoadAhead(kart,-4,-2)!=1 || KartAgent.RoadAhead(kart,-8,-2)!=1 ||
            KartAgent.RoadAhead(kart,-4,2)!=1 || KartAgent.RoadAhead(kart,-8,2)!=1) reverseSide=0;
        kart.stopDrift();
        kart.Boost_time = 0;
        // The kart is physically stationary; discard stale commanded motor speed.
        kart.currentspeed = Mathf.Clamp(Vector3.Dot(body.linearVelocity,transform.forward),-2,2);
        reverseRemaining = .5f;
        nextReverse = Time.time + 5;
        ReverseRecoveries++;
        reversedSinceProgress = true;
        kart.Controls.SetRaceActions(-reverseSide,-.55f,false);
        return true;
    }

    void Recover()
    {
        RecoveryCount++;
        body.isKinematic = false;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.position = safePosition;
        body.rotation = safeRotation;
        transform.SetPositionAndRotation(safePosition, safeRotation);
        if (sweep) sweep.ResetSweep(safePosition);
        var bounds = GetComponent<OutOfBounds>();
        if (bounds) bounds.FellInWater = bounds.outOfBounds = bounds.PlayerBeingMoved = false;
        kart.currentspeed = kart.Boost_time = 0;
        kart.stopDrift();
        kart.Controls.SetAutonomous(true);
        kart.Controls.SetRaceActions(0, 0, false);
        offTrackTime = stuckTime = 0;
        stillTime = 0; motionAnchor = body.position; reversedSinceProgress = false;
        Physics.SyncTransforms();
        Debug.Log("PPO rival recovered after leaving the track or becoming stuck.");
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // ML-Agents requests a final observation during scene teardown, when
        // checkpoint children may already have been destroyed.
        if (!isActiveAndEnabled)
        {
            for (int i = 0; i < 31; i++) sensor.AddObservation(0f);
            return;
        }
        KartAgent.ObserveKart(sensor, kart, progress, body, laps.checkpoints);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        if (!RACE_MANAGER.RACE_STARTED || RACE_MANAGER.RACE_COMPLETED || reverseRemaining > 0) return;
        float throttle = PurePolicy ? KartPolicyProfile.Pedal(actions.ContinuousActions[0]) : KartAgent.ForwardThrottle(actions.ContinuousActions[0]);
        var tactics = GetComponent<RivalRaceTactics>();
        if (tactics && !PurePolicy) throttle = tactics.AdjustThrottle(throttle);
        float steering=actions.ContinuousActions[1];
        bool drift=actions.DiscreteActions[0]==1;
        var planner=GetComponent<RivalTrajectoryPlanner>();
        if(planner)planner.Guide(ref steering,ref throttle,ref drift);
        if(tactics && !tactics.CanPerformTrick)drift=false;
        kart.Controls.SetRaceActions(steering,throttle,drift);
    }
}








