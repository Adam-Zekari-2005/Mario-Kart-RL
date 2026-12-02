using System.Globalization;
using System.IO;
using Unity.MLAgents;
using UnityEngine;

// Learning-only situations: puts the PPO kart against an obstacle so that it can
// practise getting out by itself. Never chooses an action and never runs in the game.
// Opt-in: --stuck-practice=<events per race>. One race out of two in training,
// every race in evaluation, where it measures how often the policy escapes alone.
public sealed class StuckPractice : MonoBehaviour
{
    const float EscapeMetres = 15, Limit = 10;
    Player kart;
    Rigidbody body;
    TrackProgress progress;
    ItemManager items;
    System.Random random;
    float nextEvent, elapsed;
    int remaining, sector;
    string obstacle;
    Vector3 origin;

    public static int Events => MooMooRival.LearningSession && OriginalBotRace.Enabled &&
        int.TryParse(KartRunSettings.Argument("stuck-practice", "0"), out int count) ? Mathf.Clamp(count, 0, 10) : 0;

    void Start()
    {
        kart = GetComponent<Player>();
        body = GetComponent<Rigidbody>();
        progress = GetComponent<TrackProgress>();
        items = GetComponent<ItemManager>();
        // Own generator: leaves the random sequence of the race unchanged.
        random = new System.Random(KartRunSettings.Seed * 7919 + 13);
        bool active = KartRunSettings.Mode == "evaluate" || random.NextDouble() < .5;
        remaining = active ? Events : 0;
        nextEvent = Range(8, 18);
    }

    float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();

    void FixedUpdate()
    {
        if (!progress.IsReady || !RACE_MANAGER.RACE_STARTED || RACE_MANAGER.RACE_COMPLETED) return;
        if (obstacle != null)
        {
            elapsed += Time.fixedDeltaTime;
            float moved = Vector3.ProjectOnPlane(body.position - origin, Vector3.up).magnitude;
            if (moved >= EscapeMetres) Finish(true);
            else if (elapsed >= Limit) Finish(false);
            return;
        }
        if (remaining <= 0 || (nextEvent -= Time.fixedDeltaTime) > 0) return;
        if (!kart.grounded || kart.HitByBanana_ || kart.HitByShell_ || kart.GLIDER_FLY || kart.JUMP_PANEL ||
            items.isBullet || items.StarPowerUp || !TryPlace()) { nextEvent = .5f; return; }
        remaining--;
        nextEvent = Range(15, 25);
    }

    bool TryPlace()
    {
        Vector3 position = body.position;
        Quaternion rotation = body.rotation;
        float side = random.Next(2) == 0 ? -1 : 1;
        transform.rotation = rotation * Quaternion.Euler(0, side * Range(40, 110), 0);
        transform.position = position + transform.up * .4f;
        Physics.SyncTransforms();
        Vector3 forward = transform.forward;
        if (body.SweepTest(forward, out var hit, 25, QueryTriggerInteraction.Ignore) && hit.distance > 1 &&
            Mathf.Abs(Vector3.Dot(hit.normal, transform.up)) < .4f && !hit.collider.GetComponentInParent<LapCounter>() &&
            KartAgent.RoadAhead(kart, hit.distance, 0) >= 0)
        {
            Vector3 target = transform.position + forward * (hit.distance - .2f);
            transform.position = target;
            // The contact angle varies; the kart still has to find its own way out.
            transform.Rotate(0, Range(-25, 25), 0);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            kart.currentspeed = Range(0, 40);
            kart.Boost_time = 0;
            kart.stopDrift();
            var sweep = GetComponent<DontGoThroughThings>();
            if (sweep) sweep.ResetSweep(target);
            Physics.SyncTransforms();
            obstacle = hit.collider.name.Replace(",", "_");
            sector = progress.NextCheckpoint;
            origin = target;
            elapsed = 0;
            return true;
        }
        transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
        return false;
    }

    void Finish(bool escaped)
    {
        string output = Path.ChangeExtension(KartRunSettings.WorkerFile(
            KartRunSettings.Argument("mixed-output", "Training/Results/mixed-races.csv")), "practice.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        if (!File.Exists(output)) File.WriteAllText(output, "run,trial,sector,obstacle,escaped,seconds" + System.Environment.NewLine);
        File.AppendAllText(output, string.Join(",", KartRunSettings.Run.Replace(",", "_"), KartRunSettings.Episodes, sector, obstacle,
            escaped ? 1 : 0, elapsed.ToString("F2", CultureInfo.InvariantCulture)) + System.Environment.NewLine);
        obstacle = null;
    }

    // A race that ends while stuck is a failed escape, not a missing sample.
    void OnDisable() { if (obstacle != null) Finish(false); }
}
