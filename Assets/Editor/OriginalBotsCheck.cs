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
public static class OriginalBotsCheck
{
    const string Key="OriginalBotsCheck";
    static bool started; static int errors;
    static Gamepad pad;
    static OriginalBotsCheck(){EditorApplication.update+=Tick;}
    public static void RunRedShellRegression()
    {
        SessionState.SetBool(Key+"reward",false);
        SessionState.SetBool(Key+"redShell",true);
        Run();
    }
    public static void RunRewardRegression()
    {
        SessionState.SetBool(Key+"redShell",false);
        SessionState.SetBool(Key+"reward",true);
        Run();
    }
    public static void Run()
    {
        Application.logMessageReceived += (message, stack, type) => { if(type == LogType.Exception || type == LogType.Error) errors++; };
        Environment.SetEnvironmentVariable("RACE_ORIGINAL_BOTS","1");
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
        errors=0;
        Application.logMessageReceived += (message, stack, type) => { if(type == LogType.Exception || type == LogType.Error) errors++; };
        yield return null;
        var bots=Object.FindObjectsByType<ComputerDriver>(FindObjectsSortMode.None);
        var ppo=Object.FindObjectsByType<MooMooRival>(FindObjectsSortMode.None);
        var race=Object.FindAnyObjectByType<RACE_MANAGER>();
        Require(bots.Length==6&&ppo.Length==1&&race.lapCounters.Count==8,"Wrong mixed roster");
        foreach(var bot in bots)
        {
            Require(bot.HardDifficulty&&bot.path&&bot.path.childCount>10,"Invalid bot setup");
            Require(!bot.GetComponent<Player>()&&bot.GetComponent<OpponentItemManager>(),"Competing controllers");
            Debug.Log("BOT SETUP "+bot.name+" path="+bot.path.name+" nodes="+bot.path.childCount);
        }
        Debug.Log("ORIGINAL BOTS roster passed=True");
        if(SessionState.GetBool(Key+"reward",false))
        {
            var episode=ppo[0].gameObject.AddComponent<KartEpisode>();
            yield return null; // Let the real component initialize its track/body references.
            episode.enabled=false;
            episode.targetLaps=3;episode.rewardPerMetre=1;
            episode.timePenaltyPerSecond=episode.grassPenaltyPerSecond=episode.stationaryPenaltyPerSecond=0;
            episode.rewardProgressOnGrass=true;
            var progress=ppo[0].GetComponent<TrackProgress>();
            Require(progress.IsReady&&progress.CircuitLength>0,"Track not ready for reward test");
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var distance=typeof(TrackProgress).GetField("passedDistance",flags);
            var origin=(float)typeof(TrackProgress).GetField("origin",flags).GetValue(progress);
            float limit=progress.CircuitLength*3;
            var tick=typeof(KartEpisode).GetMethod("LateUpdate",flags);
            RACE_MANAGER.RACE_STARTED=true;RACE_MANAGER.RACE_COMPLETED=false;
            distance.SetValue(progress,limit+progress.CircuitLength+Mathf.Abs(origin));
            tick.Invoke(episode,null);
            Require(Mathf.Abs(episode.Score-limit)<.01f,"Fourth lap earned excess distance reward");
            distance.SetValue(progress,limit+2*progress.CircuitLength+Mathf.Abs(origin));
            tick.Invoke(episode,null);
            Require(Mathf.Abs(episode.Score-limit)<.01f,"Further distance bypassed the reward cap");
            Require((float)typeof(KartEpisode).GetField("noProgressTime",flags).GetValue(episode)==0,"Reward cap incorrectly counted physical progress as stuck");
            Debug.Log("REWARD CAP fourth lap and physical progress passed=True");
            SessionState.SetBool(Key+"reward",false);SessionState.SetBool(Key,false);EditorApplication.Exit(0);
            yield break;
        }
        if(SessionState.GetBool(Key+"redShell",false))
        {
            var items=bots[0].GetComponent<OpponentItemManager>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
            int index=Array.FindIndex(items.ItemsPossible,item=>item.name=="RedShell");
            Require(index>=0,"Red shell missing from bot inventory");
            void Set(string name,object value)=>typeof(OpponentItemManager).GetField(name,flags).SetValue(items,value);
            Set("current_item","RedShell");Set("itemIndex",index);
            Set("timeHavingItem",11f);Set("already_has_item",true);
            Set("mask",(LayerMask)0); // No raycast target: reproduce the exact timeout failure.
            items.ItemsPossible[index].SetActive(true);
            items.GetComponent<LapCounter>().Position=1;
            typeof(OpponentItemManager).GetMethod("usingItem",flags).Invoke(items,null);
            Require(!(bool)typeof(OpponentItemManager).GetField("already_has_item",flags).GetValue(items),"Expired red shell was not released");
            yield return new WaitForSeconds(.6f);
            Require(errors==0,"Red-shell timeout produced runtime errors: "+errors);
            Debug.Log("RED SHELL timeout without target passed=True");
            SessionState.SetBool(Key+"redShell",false);SessionState.SetBool(Key,false);EditorApplication.Exit(0);
            yield break;
        }
        Time.timeScale=3;
        yield return new WaitForSeconds(45);
        foreach(var bot in bots)
        {
            var lap=bot.GetComponent<LapCounter>();
            Debug.Log("BOT PROGRESS "+bot.name+" lap="+lap.LAPCOUNT+" cp="+lap.totalCheckpointVal+" node="+bot.current_node+" pos="+bot.transform.position);
            Require(lap.totalCheckpointVal>5,"Bot did not progress: "+bot.name);
        }
        yield return new WaitForSeconds(240);
        foreach(var bot in bots)
        {
            var lap=bot.GetComponent<LapCounter>();
            Debug.Log("BOT FINISH "+bot.name+" lap="+lap.LAPCOUNT+" cp="+lap.totalCheckpointVal+" finish="+lap.endPosition);
            Require(lap.endPosition>0,"Bot did not finish: "+bot.name);
        }
        Require(errors==0, "Runtime errors: "+errors);
        var learned=ppo[0].GetComponent<LapCounter>();
        Debug.Log("PPO RESULT finish="+learned.endPosition+" lap="+learned.LAPCOUNT);
        Debug.Log("ORIGINAL BOTS three laps passed=True");
        SessionState.SetBool(Key,false);EditorApplication.Exit(0);
    }
}
