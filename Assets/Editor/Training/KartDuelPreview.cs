using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class KartDuelPreview
{
    static KartDuelPreview()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                { System.Environment.SetEnvironmentVariable("KART_SPECTATOR", "0"); System.Environment.SetEnvironmentVariable("RACE_ORIGINAL_BOTS", "0"); System.Environment.SetEnvironmentVariable("MIXED_EVALUATE", "0"); System.Environment.SetEnvironmentVariable("RACE_OPPONENTS", null); }
        };
    }
    [MenuItem("Mario Kart/IA/Jouer en 1V1 contre le PPO")]
    public static void Play()
    { Start(false); }

    [MenuItem("Mario Kart/IA/Regarder Luigi (mode spectateur)")]
    public static void Spectate()
    { Start(true); }

    [MenuItem("Mario Kart/IA/Jouer avec le PPO contre 6 bots difficiles")]
    public static void PlayHardBots() { Start(false, true); }

    // Video: one race, Luigi alone against the six bots, final standings shown at the end.
    [MenuItem("Mario Kart/IA/Regarder Luigi contre 6 bots (1 course)")]
    public static void SpectateBots() { Start(true, true); }

    static void Start(bool spectator, bool originalBots = false)
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        System.Environment.SetEnvironmentVariable("MIXED_EVALUATE", "0");
        System.Environment.SetEnvironmentVariable("LEGACY_ASSISTS", "0");
        System.Environment.SetEnvironmentVariable("RACE_ORIGINAL_BOTS", originalBots ? "1" : "0");
        System.Environment.SetEnvironmentVariable("RACE_OPPONENTS", "1"); // one PPO; the bots are spawned separately
        System.Environment.SetEnvironmentVariable("KART_TRACK", "moo");
        System.Environment.SetEnvironmentVariable("KART_MODE", "model");
        System.Environment.SetEnvironmentVariable("KART_SPECTATOR", spectator ? "1" : "0");
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying = true;
    }
}
