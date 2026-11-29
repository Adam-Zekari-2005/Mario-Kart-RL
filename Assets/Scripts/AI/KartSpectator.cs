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
            race.MiniMap.SetActive(false);
            Human.GetComponent<ItemManager>().ItemUI.SetActive(false);
            Target.GetComponent<PlayerSounds>().SceneEntryFinished=true;
            if(race.finishUI)race.finishUI.SetActive(false);
            if(race.resultsUI)race.resultsUI.gameObject.SetActive(false);
        }
        Vector3 forward=Vector3.ProjectOnPlane(Target.transform.forward,Vector3.up);
        if(forward.sqrMagnitude>.01f)
            heading=Quaternion.Slerp(heading,Quaternion.LookRotation(forward,Vector3.up),1-Mathf.Exp(-8*Time.unscaledDeltaTime));
        Vector3 focus=Target.transform.position+Vector3.up*1.5f;
        Vector3 desired=Target.transform.position+heading*new Vector3(0,3.5f,-9);
        Vector3 ray=desired-focus;
        float distance=ray.magnitude;
        foreach(var hit in Physics.RaycastAll(focus,ray.normalized,distance,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(Target.transform))distance=Mathf.Min(distance,Mathf.Max(2,hit.distance-.3f));
        View.transform.position=focus+ray.normalized*distance;
        View.transform.LookAt(focus+heading*Vector3.forward*2,Vector3.up);
    }
    public void SetPaused(bool value) { paused=value;Time.timeScale=paused?0:1; }
    public void Restart()
    {
        SetPaused(false);
        SceneManager.LoadScene("MooMooMeadows");
    }
    void OnDestroy() { if(paused)Time.timeScale=1; }
    void OnGUI()
    {
        if(!ready || !Target)return;
        float width=Mathf.Min(540,Screen.width-24);
        GUILayout.BeginArea(new Rect(12,12,width,180),GUI.skin.box);
        GUILayout.Label("MODE SPECTATEUR — LUIGI (IA)");
        if(!RACE_MANAGER.RACE_STARTED)GUILayout.Label("Départ dans quelques instants…");
        else if(progress.CompletedLaps>=race.MAXLAPS)GUILayout.Label("Luigi a terminé ses "+race.MAXLAPS+" tours.");
        else GUILayout.Label($"Tour {Mathf.Min(progress.CompletedLaps+1,race.MAXLAPS)}/{race.MAXLAPS}   |   Temps : {elapsed:F1} s");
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
