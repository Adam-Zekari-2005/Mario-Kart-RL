using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RivalTrajectoryPlayCheck
{
    const string Key="RivalTrajectoryPlayCheck";
    static int stage;
    static bool errors,earlyImage,bonusImage;
    static KartSpectator previous;
    static RivalTrajectoryPlayCheck()
    {
        EditorApplication.update+=Tick;
        Application.logMessageReceived+=(text,stack,type)=>
        {if(SessionState.GetBool(Key,false)&&(type==LogType.Error||type==LogType.Exception))errors=true;};
    }
    public static void Run()
    {
        // Archived driving aids, not used by the game any more.
        System.Environment.SetEnvironmentVariable("LEGACY_ASSISTS", "1");
        SessionState.SetBool(Key,true);SessionState.SetString(Key+"deadline",DateTime.UtcNow.AddMinutes(5).Ticks.ToString());
        Environment.SetEnvironmentVariable("KART_MODE","model");
        Environment.SetEnvironmentVariable("KART_TRACK","moo");
        Environment.SetEnvironmentVariable("KART_SPECTATOR","1");
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying=true;
    }
    static void Require(bool value,string message){if(!value)throw new Exception(message);}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false))return;
        if(DateTime.UtcNow.Ticks>long.Parse(SessionState.GetString(Key+"deadline","0"))){End(false,"timeout");return;}
        if(!EditorApplication.isPlaying)return;
        Time.timeScale=5;Time.captureFramerate=60;AudioListener.volume=0;
        try
        {
            var view=UnityEngine.Object.FindAnyObjectByType<KartSpectator>();
            if(!view||!view.Target||!view.View||!view.Human)return;
            var kart=view.Target.GetComponent<Player>();
            var tactics=view.Target.GetComponent<RivalRaceTactics>();
            var planner=view.Target.GetComponent<RivalTrajectoryPlanner>();
            if(stage==0)
            {
                var panel=GameObject.Find("BoostPanel").GetComponent<Collider>();
                Collider trick=null;float distance=float.PositiveInfinity;
                foreach(var collider in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                    if(collider.isTrigger&&collider.CompareTag("TrickCollider")&&Vector3.Distance(collider.bounds.center,panel.bounds.center)<distance)
                    {trick=collider;distance=Vector3.Distance(collider.bounds.center,panel.bounds.center);}
                Require(trick&&distance<7,"Blue trick volume missing");
                var enter=typeof(RivalRaceTactics).GetMethod("OnTriggerEnter",BindingFlags.NonPublic|BindingFlags.Instance);
                enter.Invoke(tactics,new object[]{trick});
                Require(!tactics.CanPerformTrick,"Trick allowed before boost plate contact");
                RACE_MANAGER.RACE_STARTED=true;kart.trickAvailable=true;kart.REALCURRENTSPEED=60;
                Require(!kart.TryPerformTrick(),"Early trick was not blocked by real Player controller");
                enter.Invoke(tactics,new object[]{panel});
                Require(tactics.CanPerformTrick,"Trick not released after boost plate contact");
                previous=view;stage=1;view.Restart();return;
            }
            if(stage==1)
            {
                if(ReferenceEquals(view,previous))return;
                stage=2;
            }
            var progress=view.Target.GetComponent<TrackProgress>();
            if(!RACE_MANAGER.RACE_STARTED)return;
            Require(tactics.PlannedBonuses==2,"Both optional ramp routes must be available");
            if(progress.NextCheckpoint>=8&&!earlyImage)
            {earlyImage=true;Capture("early-bend.png");}
            if(progress.NextCheckpoint>=17&&!bonusImage)
            {bonusImage=true;Capture("bonus-approach.png");}
            if(progress.CompletedLaps>=3)
            {
                Require(planner.Plans>100&&planner.Corrections>0,"Trajectory supervision inactive");
                Require(view.Target.RecoveryCount==0,"Unexpected teleport recovery");
                Require(!view.Human.enabled&&view.Human.GetComponent<Rigidbody>().isKinematic,"Spectator human moved");
                Require(tactics.BoostPasses>=2,"Real boost plate missed in repeated laps");
                End(!errors,$"3 laps, ramps={tactics.RampPasses}, boost plate passes={tactics.BoostPasses}, checks={planner.Plans}, corrections={planner.Corrections}; trick timing fixture passed");
            }
        }
        catch(Exception error){End(false,error.ToString());}
    }
    static void Capture(string name)
    {
        Directory.CreateDirectory("Training/Results/trajectory-preview");
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            ScreenCapture.CaptureScreenshot("Training/Results/trajectory-preview/"+name,2);
    }
    static void End(bool pass,string result)
    {
        SessionState.SetBool(Key,false);Directory.CreateDirectory("Training/Reports");
        File.WriteAllText("Training/Reports/trajectory-play-check.txt",$"TRAJECTORY PLAY CHECK pass={pass}, errors={errors}: {result}\n");
        Debug.Log("TRAJECTORY PLAY CHECK pass="+pass+": "+result);EditorApplication.Exit(pass?0:1);
    }
}
