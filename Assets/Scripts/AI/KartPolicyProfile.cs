using Unity.InferenceEngine;
using UnityEngine;

// The single active PPO: one set of weights and one observation/decision profile,
// shared by the six-bot race and by the 1V1 against the human.
public static class KartPolicyProfile
{
    public const string ModelResource = "Kart";
    public const string ProfileResource = "KartProfile";
    [System.Serializable]
    sealed class Data { public bool roadRoute; public bool brake; public int decisionPeriod; public float brakeStart; }
    static Data Load()
    {
        var asset = Resources.Load<TextAsset>(ProfileResource);
        return asset ? JsonUtility.FromJson<Data>(asset.text) : new Data();
    }
    public static ModelAsset Model => Resources.Load<ModelAsset>(ModelResource);
    public static bool RoadRoute =>
        KartRunSettings.Argument("competition-road-route", Load().roadRoute ? "1" : "0") == "1";
    public static int DecisionPeriod
    {
        get
        {
            string requested = KartRunSettings.Argument("competition-decision-period", Load().decisionPeriod.ToString());
            return int.TryParse(requested, out int value) && value > 0 ? Mathf.Clamp(value, 1, 5) : 5;
        }
    }
    // Optional learned brake/reverse: the lowest fifth of the PPO acceleration range.
    // Above it the pedal is unchanged, so a policy that never goes there behaves identically.
    // The profile may widen this range for weights that were trained with it.
    static float? brakeStart;
    static bool? brake;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { brake = null; brakeStart = null; cachedRoute = null; }
    public static bool Brake
    {
        get
        {
            brake ??= KartRunSettings.Argument("competition-brake", Load().brake ? "1" : "0") == "1";
            return brake.Value;
        }
    }
    public static float BrakeStart
    {
        get
        {
            if (!brakeStart.HasValue)
            {
                float value = Load().brakeStart;
                string requested = KartRunSettings.Argument("competition-brake-start", "");
                if (float.TryParse(requested, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float forced)) value = forced;
                brakeStart = value < 0 ? Mathf.Clamp(value, -.9f, -.1f) : -.6f;
            }
            return brakeStart.Value;
        }
    }
    public static float Pedal(float action) => Pedal(action, Brake);
    public static float Pedal(float action, bool braking) => braking && action < BrakeStart
        ? Mathf.Max(-1, (action - BrakeStart) / (1 + BrakeStart))
        : KartAgent.ForwardThrottle(action);
    static Transform cachedRoute;
    // Observation only: this path never produces a steering command for the PPO.
    public static Transform Route(Transform itemPath)
    {
        if (!RoadRoute) return itemPath;
        if (!cachedRoute)
        {
            var roads = GameObject.Find("AI PATHS");
            cachedRoute = roads && roads.transform.childCount > 0 ? roads.transform.GetChild(0) : null;
        }
        return cachedRoute ? cachedRoute : itemPath;
    }
}
