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
public static class KartStarCheck
{
    const string Key="KartStarCheck";
    static bool started;
    static Gamepad pad;
    static KartStarCheck(){EditorApplication.update+=Tick;}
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
        var human=GameObject.FindGameObjectWithTag("Player").GetComponent<ItemManager>();
        ItemManager rival=null;
        foreach(var item in Object.FindObjectsByType<ItemManager>(FindObjectsSortMode.None))
            if(item!=human){rival=item;break;}
        Require(rival,"Missing rival");
        var method=typeof(ItemManager).GetMethod("UseStar",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        // Reproduce the missing optional human-only star music.
        var music=GameObject.Find("StarMusic");
        if(music) music.SetActive(false);
        human.StartCoroutine((IEnumerator)method.Invoke(human,null));
        rival.StartCoroutine((IEnumerator)method.Invoke(rival,null));
        Require(human.StarPowerUp&&rival.StarPowerUp,"Star did not activate for both racers");
        yield return new WaitForSeconds(7f);
        Require(human.StarPowerUp&&rival.StarPowerUp,"Star expired too early");
        yield return new WaitForSeconds(.7f);
        Require(!human.StarPowerUp&&!rival.StarPowerUp,"Star remained active after 7.5 seconds");
        foreach(var item in new[]{human,rival})
            for(int i=0;i<item.playerRenderers.Length&&i<item.normalMaterials.Length;i++)
                if(item.playerRenderers[i]) Require(item.playerRenderers[i].sharedMaterial==item.normalMaterials[i],"Star material remained active");
        if(music) music.SetActive(true);
        Debug.Log("STAR CHECK human and rival expire after 7.5 seconds, including missing music: passed=True");
        SessionState.SetBool(Key,false);EditorApplication.Exit(0);
    }
}