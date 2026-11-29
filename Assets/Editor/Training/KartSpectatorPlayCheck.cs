using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class KartSpectatorPlayCheck
{
    const string Key="KartSpectatorPlayCheck";
    static Vector3 humanStart;
    static int stage;
    static KartSpectator oldSpectator;
    static bool errors;
    static KartSpectator spectator;
    static KartSpectatorPlayCheck()
    {
        EditorApplication.update+=Tick;
        Application.logMessageReceived+=(text,stack,type)=>
        {if(SessionState.GetInt(Key,0)==1 && (type==LogType.Error || type==LogType.Exception))errors=true;};
    }
    public static void Run()
    {
        SessionState.SetInt(Key,1);
        SessionState.SetString(Key+"deadline",DateTime.UtcNow.AddMinutes(3).Ticks.ToString());
        Environment.SetEnvironmentVariable("KART_MODE","model");
        Environment.SetEnvironmentVariable("KART_SPECTATOR","1");
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying=true;
    }
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    static void Tick()
    {
        int state=SessionState.GetInt(Key,0);
        if(state==0)return;
        if(state==2 && !EditorApplication.isPlayingOrWillChangePlaymode)
        {SessionState.SetInt(Key,0);EditorApplication.Exit(SessionState.GetBool(Key+"pass",false)?0:1);return;}
        if(state!=1)return;
        if(DateTime.UtcNow.Ticks>long.Parse(SessionState.GetString(Key+"deadline","0"))){End(false,"timeout");return;}
        if(!EditorApplication.isPlaying)return;
        AudioListener.volume=0;Time.timeScale=5;Time.captureFramerate=60;Application.targetFrameRate=-1;
        try
        {
            spectator=UnityEngine.Object.FindAnyObjectByType<KartSpectator>();
            if(!spectator || !spectator.View || !spectator.Human || !RACE_MANAGER.RACE_STARTED)return;
            if(stage==0){humanStart=spectator.Human.transform.position;stage=1;}
            if(stage==1 && spectator.Target.GetComponent<TrackProgress>().CheckpointsPassed>=3)
            {
                Require((spectator.Human.transform.position-humanStart).magnitude<.01f,"Human moved without a driver");
                Require(!spectator.Human.enabled && spectator.Human.GetComponent<Rigidbody>().isKinematic,"Human not isolated");
                Require(spectator.View.enabled && !spectator.View.targetTexture,"Spectator screen camera inactive");
                Require(Vector3.Distance(spectator.View.transform.position,spectator.Target.transform.position)<20,"Camera did not follow Luigi");
                spectator.SetPaused(true);Require(Time.timeScale==0,"Pause failed");
                spectator.SetPaused(false);Require(Time.timeScale==1,"Resume failed");
                oldSpectator=spectator;stage=2;spectator.Restart();return;
            }
            if(stage==2 && !ReferenceEquals(spectator,oldSpectator))
                End(!errors,"AI progressed; human stationary; camera followed; pause/resume and replay passed");
        }
        catch(Exception error){End(false,error.ToString());}
    }
    static void End(bool pass,string reason)
    {
        Directory.CreateDirectory("Training/Reports");
        File.WriteAllText("Training/Reports/spectator-check.txt",$"SPECTATOR CHECK pass={pass}, errors={errors}: {reason}\n");
        Debug.Log("SPECTATOR CHECK pass="+pass+": "+reason);
        SessionState.SetBool(Key+"pass",pass);SessionState.SetInt(Key,2);EditorApplication.isPlaying=false;
    }
}
