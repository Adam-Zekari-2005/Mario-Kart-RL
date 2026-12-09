using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Fixed seeded series. The human is absent from evaluation so results are comparable.
public sealed class MixedRaceEvaluation : MonoBehaviour
{
    public static bool Enabled => KartRunSettings.Argument("mixed-evaluate","0")=="1";
    public static int Trial { get; private set; }
    bool ending;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset(){Trial=0;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        if(scene.name=="MooMooMeadows" && Enabled)
            new GameObject("Seeded PPO evaluation").AddComponent<MixedRaceEvaluation>();
    }
    IEnumerator Start()
    {
        MixedRaceMetrics.Saved+=Finished;
        yield return null;
        var rival=FindAnyObjectByType<MooMooRival>();
        if(!rival){Debug.LogError("Mixed evaluation requires a PPO rival.");yield break;}
        BeginRace();
    }
    public static void RemoveHuman()
    {
        var human=GameObject.FindGameObjectWithTag("Player");
        var race=Object.FindAnyObjectByType<RACE_MANAGER>();
        race.lapCounters.Remove(human.GetComponent<LapCounter>());
        human.GetComponent<Player>().enabled=false;
        human.GetComponent<Rigidbody>().isKinematic=true;
        foreach(var collider in human.GetComponentsInChildren<Collider>())collider.enabled=false;
        var assist=human.GetComponent<SoloPlayerAssist>();if(assist)assist.enabled=false;
        human.GetComponent<Minimap>().playerInMap.gameObject.SetActive(false);
    }
    public static void BeginRace()
    {
        RemoveHuman();
        var race=Object.FindAnyObjectByType<RACE_MANAGER>();
        race.StopAllCoroutines();
        GameObject.Find("SceneEntryCamera")?.SetActive(false);
        GameObject.Find("FadeInOut")?.SetActive(false);
        race.enableAllSets();race.CourseNameUI.SetActive(false);race.CountDownTimer.SetActive(false);
        race.BackCam.SetActive(false);race.FrontFPCam.SetActive(false);
        race.FrontCam.GetComponent<UtilityFunctions>()?.StopAllCoroutines();
        race.FrontCam.SetActive(true);race.FrontCam.GetComponent<Animator>().enabled=false;
        race.FrontCam.GetComponent<Camera>().enabled=true;
        foreach(var player in Object.FindObjectsByType<Player>(FindObjectsSortMode.None))
            player.GetComponent<PlayerSounds>().SceneEntryFinished=true;
        RACE_MANAGER.RACE_COMPLETED=false;RACE_MANAGER.RACE_STARTED=true;
        if(Application.isBatchMode || Enabled){QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;}
        if(Enabled){Time.timeScale=1;Time.captureFramerate=60;}
    }
    void Finished(string reason)
    {
        if(ending)return;ending=true;StartCoroutine(Next());
    }
    IEnumerator Next()
    {
        yield return null;
        // Watched in the editor or a window: leave the final standings on screen before the next race.
        if(!Application.isBatchMode)yield return new WaitForSecondsRealtime(8);
        Trial++;
        int count=int.TryParse(KartRunSettings.Argument("mixed-trials","20"),out var n)?Mathf.Max(1,n):20;
        if(Trial>=count)
        {
            Debug.Log("MIXED EVALUATION COMPLETE trials="+Trial);
#if UNITY_EDITOR
            if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(0);
            else UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
            yield break;
        }
        RACE_MANAGER.RACE_STARTED=RACE_MANAGER.RACE_COMPLETED=RACE_MANAGER.raceFinishStuff=false;
        RACE_MANAGER.countDownTime=0;
        SceneManager.LoadScene("MooMooMeadows");
    }
    void OnGUI()
    {
        if(Application.isBatchMode)return;
        int total=int.TryParse(KartRunSettings.Argument("mixed-trials","20"),out var n)?Mathf.Max(1,n):20;
        GUI.Box(new Rect(12,Screen.height-58,440,44),$"Évaluation de Luigi — course {Mathf.Min(Trial+1,total)}/{total}" );
    }
    void OnDestroy(){MixedRaceMetrics.Saved-=Finished;}
}
