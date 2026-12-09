using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Viewing mode only: no change to Luigi's policy, physics or difficulty.
[DefaultExecutionOrder(10000)]
public sealed class KartSpectator : MonoBehaviour
{
    public MooMooRival Target { get; private set; }
    public Camera View { get; private set; }
    public Player Human { get; private set; }
    RACE_MANAGER race;
    TrackProgress progress;
    ItemManager inventory;
    Camera[] cameras;
    Quaternion heading;
    float elapsed;
    bool paused, ready;
    // Video capture only: H hides the panel, C cycles the camera angles. Luigi's driving is unchanged.
    bool hidePanel, showMap=true;
    int cameraMode, shownMode=-1;
    static readonly string[] CameraNames = { "Poursuite", "Ras du sol", "Face", "Côté", "Drone", "Orbite" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }
    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MooMooMeadows" && KartRunSettings.Argument("kart-spectator", "0") == "1")
            new GameObject("Spectateur de Luigi").AddComponent<KartSpectator>();
    }
    IEnumerator Start()
    {
        yield return null; // the race spawns its rival before Start completes
        Target = FindAnyObjectByType<MooMooRival>();
        if (!Target) { Debug.LogError("Mode spectateur : rival absent."); enabled=false; yield break; }
        Human = GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
        Human.Controls.SetAutonomous(true);
        Human.Controls.SetRaceActions(0,0,false);
        Human.enabled=false;
        var assist=Human.GetComponent<SoloPlayerAssist>();
        if(assist)assist.enabled=false;
        var body=Human.GetComponent<Rigidbody>();
        body.linearVelocity=body.angularVelocity=Vector3.zero;body.isKinematic=true;
        foreach(var collider in Human.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        foreach(var renderer in Human.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
        Human.GetComponent<Minimap>().playerInMap.gameObject.SetActive(false);

        race=FindAnyObjectByType<RACE_MANAGER>();
        progress=Target.GetComponent<TrackProgress>();
        inventory=Target.GetComponent<ItemManager>();
        var original=race.FrontCam.GetComponent<Camera>();
        View=new GameObject("Camera spectateur").AddComponent<Camera>();
        View.transform.SetParent(transform,false);
        View.CopyFrom(original);View.targetTexture=null;View.rect=new Rect(0,0,1,1);
        View.depth=100;View.fieldOfView=65;View.tag="MainCamera";
        cameras=FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        foreach(var buffer in FindObjectsByType<GetRes>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        { var screen=buffer.GetComponent<Renderer>();if(screen)screen.enabled=false; }
        foreach(var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Include,FindObjectsSortMode.None))listener.enabled=false;
        View.gameObject.AddComponent<AudioListener>();
        heading=Quaternion.LookRotation(Vector3.ProjectOnPlane(Target.transform.forward,Vector3.up),Vector3.up);
        ready=true;
        SetPaused(false);
    }
    void Update()
    {
        if(!ready)return;
        if(KartKeyboard.GetKeyDown(KeyCode.P))SetPaused(!paused);
        if(KartKeyboard.GetKeyDown(KeyCode.R)){Restart();return;}
        if(KartKeyboard.GetKeyDown(KeyCode.H))hidePanel=!hidePanel;
        if(KartKeyboard.GetKeyDown(KeyCode.M))showMap=!showMap;
        if(KartKeyboard.GetKeyDown(KeyCode.C))cameraMode=(cameraMode+1)%CameraNames.Length;
        if(RACE_MANAGER.RACE_STARTED && progress.CompletedLaps<race.MAXLAPS)elapsed+=Time.deltaTime;
    }
    void LateUpdate()
    {
        if(!ready || !Target)return;
        foreach(var camera in cameras)if(camera && camera!=View)camera.enabled=false;
        View.enabled=true;
        if(RACE_MANAGER.RACE_STARTED)
        {
            race.CoinCounter.SetActive(false);race.LapCounter.SetActive(false);race.PositionCounter.SetActive(false);
            race.MiniMap.SetActive(showMap); // M: map with every racer (video)
            Human.GetComponent<ItemManager>().ItemUI.SetActive(false);
            Target.GetComponent<PlayerSounds>().SceneEntryFinished=true;
            if(race.finishUI)race.finishUI.SetActive(false);
            if(race.resultsUI)race.resultsUI.gameObject.SetActive(false);
        }
        Vector3 forward=Vector3.ProjectOnPlane(Target.transform.forward,Vector3.up);
        if(forward.sqrMagnitude>.01f)
            heading=Quaternion.Slerp(heading,Quaternion.LookRotation(forward,Vector3.up),1-Mathf.Exp(-8*Time.unscaledDeltaTime));
        Vector3 focus=Target.transform.position+Vector3.up*1.5f;
        if(cameraMode==0)
        {
            View.fieldOfView=65;shownMode=0;
            Vector3 desired=Target.transform.position+heading*new Vector3(0,3.5f,-9);
            View.transform.position=Unblocked(focus,desired);
            View.transform.LookAt(focus+heading*Vector3.forward*2,Vector3.up);
            return;
        }
        Vector3 offset; Vector3 look; float fov=65;
        switch(cameraMode)
        {
            case 1: offset=new Vector3(0,.9f,-4.5f);look=focus+heading*Vector3.forward*6-Vector3.up*.6f;fov=80;break;
            case 2: offset=new Vector3(0,1.8f,9);look=focus;fov=60;break;
            case 3: offset=new Vector3(7,1.2f,1);look=focus;fov=60;break;
            case 4: offset=new Vector3(0,16,-18);look=focus+heading*Vector3.forward*4;fov=55;break;
            default:
                float angle=Time.time*.45f;
                offset=new Vector3(Mathf.Sin(angle)*8,2.5f,Mathf.Cos(angle)*8);look=focus;fov=60;break;
        }
        View.fieldOfView=Mathf.Lerp(View.fieldOfView,fov,1-Mathf.Exp(-6*Time.unscaledDeltaTime));
        Vector3 target=Unblocked(focus,Target.transform.position+heading*offset);
        // cut straight to a new angle: sliding between angles crossed through Luigi
        bool cut=shownMode!=cameraMode;shownMode=cameraMode;
        if(cut)View.fieldOfView=fov;
        View.transform.position=cut?target:Vector3.Lerp(View.transform.position,target,1-Mathf.Exp(-10*Time.unscaledDeltaTime));
        View.transform.LookAt(look,Vector3.up);
    }
    Vector3 Unblocked(Vector3 focus,Vector3 desired)
    {
        Vector3 ray=desired-focus;
        float distance=ray.magnitude;
        foreach(var hit in Physics.RaycastAll(focus,ray.normalized,distance,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(Target.transform))distance=Mathf.Min(distance,Mathf.Max(2,hit.distance-.3f));
        return focus+ray.normalized*distance;
    }
    public void SetPaused(bool value) { paused=value;Time.timeScale=paused?0:1; }
    public void Restart()
    {
        SetPaused(false);
        SceneManager.LoadScene("MooMooMeadows");
    }
    void OnDestroy() { if(paused)Time.timeScale=1; }
    // Racers in race order, without the hidden human kart.
    System.Collections.Generic.List<LapCounter> Standings()
    {
        var list=new System.Collections.Generic.List<LapCounter>();
        foreach(var racer in race.lapCounters)
            if(racer && racer.gameObject!=Human.gameObject)list.Add(racer);
        list.Sort((a,b)=>a.Position.CompareTo(b.Position));
        return list;
    }
    string PlaceText()
    {
        if(race.lapCounters.Count<3)return "";
        var standings=Standings();
        int place=standings.IndexOf(Target.GetComponent<LapCounter>())+1;
        return place>0?$"   |   Place : {place}/{standings.Count}":"";
    }
    GUIStyle titleStyle,rowStyle,luigiStyle;
    float finalTime=-1;
    void DrawFinalStandings()
    {
        if(finalTime<0)finalTime=elapsed;
        if(titleStyle==null)
        {
            titleStyle=new GUIStyle(GUI.skin.label){fontSize=34,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white}};
            rowStyle=new GUIStyle(GUI.skin.label){fontSize=26,normal={textColor=Color.white}};
            luigiStyle=new GUIStyle(rowStyle){fontStyle=FontStyle.Bold,normal={textColor=new Color(.35f,1f,.45f)}};
        }
        var standings=Standings();
        float width=560,height=110+standings.Count*42;
        var area=new Rect((Screen.width-width)/2,(Screen.height-height)/2,width,height);
        GUI.color=new Color(0,0,0,.8f);GUI.DrawTexture(area,Texture2D.whiteTexture);GUI.color=Color.white;
        GUILayout.BeginArea(new Rect(area.x+30,area.y+16,width-60,height-24));
        GUILayout.Label("Classement final",titleStyle);
        GUILayout.Space(10);
        var luigi=Target.GetComponent<LapCounter>();
        for(int i=0;i<standings.Count;i++)
        {
            bool isLuigi=standings[i]==luigi;
            string name=isLuigi?$"Luigi (IA PPO)   {finalTime:F1} s":standings[i].gameObject.name;
            GUILayout.Label($"{i+1}.  {name}",isLuigi?luigiStyle:rowStyle);
        }
        GUILayout.EndArea();
    }
    void OnGUI()
    {
        if(!ready || !Target)return;
        // Race against the bots (one race, or the 20-race measurement which waits 8 s): show the standings at the end.
        if(OriginalBotRace.Enabled && progress.CompletedLaps>=race.MAXLAPS)DrawFinalStandings();
        if(hidePanel)return;
        float width=Mathf.Min(540,Screen.width-24);
        GUILayout.BeginArea(new Rect(12,12,width,180),GUI.skin.box);
        GUILayout.Label("MODE SPECTATEUR — LUIGI (IA)   |   Caméra : "+CameraNames[cameraMode]+" (C)   |   Carte : M   |   Masquer : H");
        if(!RACE_MANAGER.RACE_STARTED)GUILayout.Label("Départ dans quelques instants…");
        else if(progress.CompletedLaps>=race.MAXLAPS)GUILayout.Label("Luigi a terminé ses "+race.MAXLAPS+" tours.");
        else GUILayout.Label($"Tour {Mathf.Min(progress.CompletedLaps+1,race.MAXLAPS)}/{race.MAXLAPS}   |   Temps : {elapsed:F1} s"+PlaceText());
        GUILayout.Label($"Vitesse : {Mathf.Max(0,Target.GetComponent<Player>().REALCURRENTSPEED):F0} unités/s   |   Objet : {ItemName(inventory.current_Item)}");
        var planner=Target.GetComponent<RivalTrajectoryPlanner>();
        if(planner)GUILayout.Label("Anticipation : "+planner.Decision);
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(paused?"Reprendre (P)":"Pause (P)"))SetPaused(!paused);
        if(GUILayout.Button("Revoir la course (R)"))Restart();
        GUILayout.EndHorizontal();GUILayout.EndArea();
    }
    static string ItemName(string item)
    {
        switch(item)
        {
            case "Banana":return "Banane";case "TripleBananas":return "3 bananes";
            case "GreenShell":return "Carapace verte";case "TripleGreenShells":return "3 carapaces vertes";
            case "RedShell":return "Carapace rouge";case "TripleRedShells":return "3 carapaces rouges";
            case "BlueShell":return "Carapace bleue";case "Mushroom":return "Champignon";
            case "TripleMushroom":return "3 champignons";case "GoldenMushroom":return "Champignon doré";
            case "Coin":return "Pièce";case "Bobomb-Hold":return "Bombe";
            case "ItemStar":return "Étoile";case "Bullet":return "Bullet Bill";
            default:return "Aucun";
        }
    }
}
