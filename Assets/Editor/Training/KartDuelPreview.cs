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
                System.Environment.SetEnvironmentVariable("KART_SPECTATOR", "0");
        };
    }
    [MenuItem("Mario Kart/IA/Jouer contre Luigi (modele PPO)")]
    public static void Play()
    { Start(false); }

    [MenuItem("Mario Kart/IA/Regarder Luigi (mode spectateur)")]
    public static void Spectate()
    { Start(true); }

    static void Start(bool spectator)
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        System.Environment.SetEnvironmentVariable("KART_TRACK", "moo");
        System.Environment.SetEnvironmentVariable("KART_MODE", "model");
        System.Environment.SetEnvironmentVariable("KART_SPECTATOR", spectator ? "1" : "0");
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying = true;
    }
}
