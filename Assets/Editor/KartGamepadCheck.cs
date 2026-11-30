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
public static class KartGamepadCheck
{
    const string Key="KartGamepadCheck";
    static bool started;
    static Gamepad pad;
    static KartGamepadCheck(){EditorApplication.update+=Tick;}
    public static void Run()
    {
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
        InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        pad=InputSystem.AddDevice<Gamepad>();pad.MakeCurrent();Send(new GamepadState());yield return null;
        var input=new KartDriveInput();var menu=Object.FindAnyObjectByType<KartRaceMenu>();Require(menu,"Missing race menu");
        Send(new GamepadState{leftStick=new Vector2(.7f,0),rightTrigger=.65f,leftTrigger=.3f});yield return null;
        Require(input.GetAxis("Horizontal")>.4f,"Stick direction missing");
        Require(Mathf.Abs(input.Throttle-.65f)<.01f&&Mathf.Abs(input.Brake-.3f)<.01f,"Analog triggers lost");
        Require(input.GetKey(KeyCode.Space)&&input.GetKey(KeyCode.S),"Trigger mapping missing");
        Send(new GamepadState().WithButton(GamepadButton.South).WithButton(GamepadButton.North).WithButton(GamepadButton.LeftShoulder).WithButton(GamepadButton.RightShoulder));yield return null;
        Require(input.GetKeyDown(KeyCode.V)&&input.GetKeyDown(KeyCode.R)&&input.GetKeyDown(KeyCode.RightShift)&&input.GetKeyDown(KeyCode.LeftControl),"Button mappings missing");
        Send(new GamepadState());yield return null;Require(input.GetKeyUp(KeyCode.V),"Drift release missing");
        var ai=new KartDriveInput();ai.SetAutonomous(true);ai.SetRaceActions(-.4f,.7f,true);
        var human=GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
        var charge=typeof(Player).GetField("Drift_time",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        charge.SetValue(human,2f);
        Send(new GamepadState().WithButton(GamepadButton.Start));yield return null;
        Require(menu.CurrentPage==KartRaceMenu.Page.Menu&&Time.timeScale==0&&KartGamepad.Blocked,"Options did not pause");
        Require(Mathf.Approximately((float)charge.GetValue(human),2f),"Pause consumed the drift charge");
        Require(!input.GetKey(KeyCode.V)&&input.Throttle==0&&input.GetAxis("Horizontal")==0,"Gameplay input leaked into pause");
        Require(ai.GetKey(KeyCode.V)&&Mathf.Abs(ai.Throttle-.7f)<.01f&&Mathf.Abs(ai.GetAxis("Horizontal")+.4f)<.01f,"AI input changed");
        string output=Path.GetFullPath("../Tools/GamepadPreviews");Directory.CreateDirectory(output);
        Send(new GamepadState());yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"Options.png"));yield return new WaitForSecondsRealtime(.5f);
        Send(new GamepadState().WithButton(GamepadButton.South));yield return null;
        Require(menu.CurrentPage==KartRaceMenu.Page.Controls,"Cross did not open controls");
        Send(new GamepadState());yield return null;yield return new WaitForSecondsRealtime(.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"Controller.png"));yield return new WaitForSecondsRealtime(.5f);
        Send(new GamepadState().WithButton(GamepadButton.East));yield return null;
        Require(menu.CurrentPage==KartRaceMenu.Page.Menu,"Circle did not return");
        Send(new GamepadState());yield return null;Send(new GamepadState().WithButton(GamepadButton.Start));yield return null;
        Require(menu.CurrentPage==KartRaceMenu.Page.Closed&&Time.timeScale==1&&!KartGamepad.Blocked,"Options did not resume");
        Send(new GamepadState());yield return null;
        InputSystem.RemoveDevice(pad);KartKeyboard.TestHeld=k=>k==KeyCode.UpArrow;yield return null;
        Require(input.Throttle==1&&input.GetKey(KeyCode.Space),"Keyboard fallback broken");KartKeyboard.TestHeld=null;
        Debug.Log("GAMEPAD CHECK inputs, pause, navigation, disconnect and AI isolation passed=True");
        menu.Open();menu.Show(KartRaceMenu.Page.Restart);menu.RestartRace();yield return null;yield return new WaitForSecondsRealtime(1);
        var nextMenu=Object.FindAnyObjectByType<KartRaceMenu>();Require(nextMenu&&nextMenu!=menu,"Restart did not recreate menu");
        Require(Time.timeScale==1&&!KartGamepad.Blocked&&!RACE_MANAGER.RACE_COMPLETED,"Restart retained pause or result");
        var race=Object.FindAnyObjectByType<RACE_MANAGER>();Require(race.lapCounters.Count==8,"Restart lost racers");
        foreach(var lap in race.lapCounters)Require(lap.LAPCOUNT==1&&lap.endPosition==0,"Restart retained progression");
        Debug.Log("GAMEPAD CHECK restart passed=True");SessionState.SetBool(Key,false);EditorApplication.Exit(0);
    }
}
