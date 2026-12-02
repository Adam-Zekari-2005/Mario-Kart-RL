using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MixedRaceTools
{
    [MenuItem("Mario Kart/IA/Evaluer le PPO seul contre les bots - 20 courses")]
    public static void Evaluate()
    {
        if(EditorApplication.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        ConfigureEvaluation();
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying=true;
    }
    public static void EvaluateBatch()
    {
        ConfigureEvaluation();
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying=true;
    }
    static void ConfigureEvaluation()
    {
        Environment.SetEnvironmentVariable("RACE_ORIGINAL_BOTS","1");
        Environment.SetEnvironmentVariable("MIXED_EVALUATE","1");
        Environment.SetEnvironmentVariable("LEGACY_ASSISTS","0");
        Environment.SetEnvironmentVariable("KART_MODE","model");
        Environment.SetEnvironmentVariable("KART_TRACK","moo");
        Environment.SetEnvironmentVariable("KART_SPECTATOR","1");
        Environment.SetEnvironmentVariable("KART_RUN","ppo-unassisted-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
    }
    [MenuItem("Mario Kart/Apprentissage/Compiler l'entrainement contre les bots")]
    public static void BuildCompetition() { KartTrainingSetup.BuildCompetition(); }
}
