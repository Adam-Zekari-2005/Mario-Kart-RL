using System.Linq;
using UnityEngine;

// Reconnect the original waypoint driver and original item logic to the migrated kart.
public static class OriginalBotRace
{
    public static bool Enabled => KartRunSettings.Argument("race-original-bots", "0") == "1";

    // Share of learning races run without bots (--chrono-share, 0 by default): the PPO races the clock alone.
    public static float ChronoShare => float.TryParse(KartRunSettings.Argument("chrono-share", "0"),
        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
        out float share) ? Mathf.Clamp01(share) : 0;

    // Bots motor multiplier (--bots-motor, env BOTS_MOTOR): 1.15 by default (close races with the PPO, 9 December); 1 = old normal motor; 1.35 = same number as the PPO.
    public static float BotsMotor => float.TryParse(KartRunSettings.Argument("bots-motor", "1.15"),
        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
        out float motor) ? Mathf.Clamp(motor, 1, 1.5f) : 1.15f;

    public static void Spawn(Player human, RaceRoster roster)
    {
        bool chrono = MooMooRival.LearningSession && KartRunSettings.Mode == "train" && Random.value < ChronoShare;
        int bots = chrono ? 0 : 6;
        var grid = GameObject.Find("gate_WhiteLine18__mm_StartGrad").transform;
        var paths = GameObject.Find("AI PATHS").transform;
        var race = Object.FindAnyObjectByType<RACE_MANAGER>();
        race.MAXLAPS = 3;
        for (int i = 1; i <= bots; i++)
        {
            var position = grid.TransformPoint(roster.gridSlots[i]) - human.transform.forward * 1.9f;
            position.y = human.transform.position.y;
            var kart = Object.Instantiate(human, position, human.transform.rotation);
            kart.name = roster.drivers[i].driverName;
            kart.tag = "Opponent";
            kart.enabled = false;
            foreach (var camera in kart.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var listener in kart.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            var items = kart.GetComponent<ItemManager>();
            var sounds = kart.GetComponent<PlayerSounds>();
            items.enabled = false; sounds.enabled = false;
            var assist = kart.GetComponent<SoloPlayerAssist>();
            if (assist) { assist.enabled = false; Object.Destroy(assist); }
            var episode = kart.GetComponent<KartEpisode>();
            if (episode) { episode.enabled = false; Object.Destroy(episode); }
            var progress = kart.GetComponent<TrackProgress>();
            if (progress) { progress.enabled = false; Object.Destroy(progress); }
            roster.drivers[i].Apply(kart);

            var driver = kart.gameObject.AddComponent<ComputerDriver>();
            driver.HardDifficulty = true;
            driver.playerscript = human;
            driver.path = paths.GetChild((i - 1) % paths.childCount);
            driver.mask = kart.mask;
            // x1.15 by default (see BotsMotor).
            driver.MotorScale = BotsMotor;
            driver.max_speed = driver.Desired_Max_Speed = 90 * BotsMotor;
            driver.Boost_Speed = 110 * BotsMotor;
            driver.turnSpeedDivider = 10;
            driver.RayCastPos = kart.raycastPos;
            driver.DriftPS = kart.DriftPS;
            driver.BoostPS = kart.Boost_PS;
            driver.BoostBurstPS = kart.BoostBurstPS;
            driver.dustPS = kart.dustParticles.gameObject;
            driver.exhaustParticles = kart.exhaustDust.gameObject;
            driver.tires = kart.tires.Select(t => t.transform).ToArray();
            driver.frontLeftTire = kart.Tires.transform.GetChild(0).GetChild(0);
            driver.frontRightTire = kart.Tires.transform.GetChild(1).GetChild(0);
            driver.GLider = kart.glider;
            driver.DriverAnim = kart.Driver;
            driver.startBoostDust = kart.AccelBeforeStartDust;
            driver.tireRenderers = kart.tireRenderers;
            driver.axels = kart.tireArms;
            driver.TireParents = kart.TireParents;
            driver.antiGravityTirePositions = kart.antiGravityTirePositions;
            driver.antiGravityTireColor = kart.antiGravityTireColor;
            driver.kartMat = new Material(kart.kartMat);
            driver.isDirtTrack = kart.Is_Dirt_Track;

            var opponent = kart.gameObject.AddComponent<OpponentItemManager>();
            opponent.ItemsPossible = items.item_gameobjects;
            opponent.greenShell = items.shell; opponent.redShell = items.redShell;
            opponent.Banana = items.banana; opponent.Blueshell = items.BlueShell;
            opponent.bobomb = items.bobomb; opponent.coin = items.coin;
            opponent.shellPos = items.shellSpawnPos; opponent.shellposBack = items.backshellPos;
            opponent.bananaPos = items.BananaSpawnPos; opponent.coinPos = items.coinSpawnPos;
            opponent.mask = kart.mask; opponent.path = items.path; opponent.path2 = items.path1;
            opponent.bulletPlayer = items.bulletPlayer; opponent.kart = items.kart;
            var validRenderers = Enumerable.Range(0, items.playerRenderers.Length).Where(n => items.playerRenderers[n] && n < items.normalMaterials.Length).ToArray();
            opponent.normalMaterials = validRenderers.Select(n => items.normalMaterials[n]).ToArray();
            opponent.playerRenderers = validRenderers.Select(n => items.playerRenderers[n]).ToArray();
            opponent.starMat = items.starMat; opponent.starPS = items.starPS;
            var audio = kart.gameObject.AddComponent<ComputerDriverSounds>();
            audio.kartSound = sounds.kartSound; audio.kartIdle = sounds.kartIdle; audio.BulletSounds = sounds.BulletSounds;
            race.lapCounters.Add(kart.GetComponent<LapCounter>());
            Object.Destroy(items); Object.Destroy(sounds); Object.Destroy(kart);
        }
        foreach(var racer in race.lapCounters) racer.gameObject.AddComponent<FairRaceStart>();
        if (MooMooRival.LearningSession) Unity.MLAgents.Academy.Instance.StatsRecorder.Add("Duel/Chrono", chrono ? 1 : 0);
        var learned=Object.FindAnyObjectByType<MooMooRival>();
        learned.gameObject.AddComponent<MixedRaceMetrics>();
        if(StuckPractice.Events>0)learned.gameObject.AddComponent<StuckPractice>();
        if(MooMooRival.LearningSession) MixedRaceEvaluation.RemoveHuman();
        Physics.SyncTransforms();
    }
}
