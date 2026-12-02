using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class FairStartCheck
{
    const string Key="FairStartCheck";
    static bool started; static int errors;
    static Gamepad pad;
    static FairStartCheck(){EditorApplication.update+=Tick;}
    public static void Run() { Begin(true); }
    // Same unique PPO and same launch rule in the 1V1 against the human.
    public static void RunDuel() { Begin(false); }
    static void Begin(bool bots)
    {
        Application.logMessageReceived += (message, stack, type) => { if(type == LogType.Exception || type == LogType.Error) errors++; };
        Environment.SetEnvironmentVariable("RACE_ORIGINAL_BOTS",bots?"1":"0");
        Environment.SetEnvironmentVariable("RACE_OPPONENTS","1");
        Environment.SetEnvironmentVariable("LEGACY_ASSISTS","0");
        SessionState.SetBool(Key+"bots",bots);
        Environment.SetEnvironmentVariable("KART_MODE","model");
        SessionState.SetBool(Key,true);SessionState.SetString(Key+"deadline",DateTime.UtcNow.AddMinutes(6).Ticks.ToString());
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        if (!Application.isBatchMode)
        {
            var view=EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
            view.Show();view.Focus();
        }
        EditorApplication.isPlaying=true;
    }
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false))return;
        if(DateTime.UtcNow.Ticks>long.Parse(SessionState.GetString(Key+"deadline","0"))) { Debug.LogError("Gamepad check timed out");EditorApplication.Exit(1);return; }
        if(!EditorApplication.isPlaying||started||Time.timeSinceLevelLoad<1)return;
        started=true;
        // Run in the player's frame loop, not the Editor's separate input-state buffer.
        var runner=new GameObject("Gamepad test coroutine").AddComponent<CanvasScaler>();
        runner.enabled=false;Object.DontDestroyOnLoad(runner.gameObject);runner.StartCoroutine(Guard(Check()));
    }
    static IEnumerator Guard(IEnumerator test)
    {
        while(true)
        {
            object next;
            try { if(!test.MoveNext())yield break;next=test.Current; }
            catch(Exception error){Debug.LogException(error);SessionState.SetBool(Key,false);EditorApplication.Exit(1);yield break;}
            yield return next;
        }
    }
    static void Send(GamepadState value){InputSystem.QueueStateEvent(pad,value);}
    static IEnumerator Check()
    {
        yield return null;
        Require(Object.FindObjectsByType<MooMooRival>(FindObjectsSortMode.None).Length==1,"Expected one PPO");
        Require(Object.FindObjectsByType<RivalTrajectoryPlanner>(FindObjectsSortMode.None).Length==0,"Predictive supervisor present");
        var starts=Object.FindObjectsByType<FairRaceStart>(FindObjectsSortMode.None);
        bool bots=SessionState.GetBool(Key+"bots",true);
        int expected=bots?8:2;
        Require(starts.Length==expected,"Expected "+expected+" identical start rules, found "+starts.Length);
        Require(Object.FindObjectsByType<ComputerDriver>(FindObjectsSortMode.None).Length==(bots?6:0),"Wrong bot count");
        var model=Object.FindAnyObjectByType<MooMooRival>().GetComponent<Unity.MLAgents.Policies.BehaviorParameters>().Model;
        Require(model && model==KartPolicyProfile.Model,"The rival does not use the single active model");
        Require(Resources.Load("KartCompetition")==null,"A second active model exists");
        // Banana templates must not be live objects that a kart can destroy.
        foreach(var bot in Object.FindObjectsByType<OpponentItemManager>(FindObjectsSortMode.None))
            Require(bot.Banana && !bot.Banana.activeInHierarchy,"Unprotected bot banana template");
        foreach(var racer in Object.FindObjectsByType<Player>(FindObjectsSortMode.None))
        {
            var banana=racer.GetComponent<ItemManager>().banana;
            Require(banana && !banana.activeInHierarchy,"Unprotected kart banana template");
        }
        while(!RACE_MANAGER.RACE_STARTED)yield return null;
        yield return new WaitForFixedUpdate();
        foreach(var start in starts)
        {
            Require(start.Applied,"Missing launch bonus");
            var player=start.GetComponent<Player>();
            var bot=start.GetComponent<ComputerDriver>();
            Require(player ? player.Boost_time>.7f && player.boost_speed==110 : bot.boost_time>.7f && bot.Boost_Speed==110,"Unequal launch boost");
        }
        Debug.Log("FAIR START "+(bots?"six bots":"1V1")+": "+expected+" launch boosts + single model + no trajectory supervisor passed=True");
        SessionState.SetBool(Key,false);EditorApplication.Exit(0);
    }
}