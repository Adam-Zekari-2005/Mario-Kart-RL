using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Real colliders, timers and motor controls in the race scene.
[InitializeOnLoad]
public static class RivalDefectPlayChecks
{
    const string Key = "RivalDefectPlayChecks";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static MooMooRival rival;
    static Player kart;
    static Rigidbody body;
    static Banana banana;
    static Collider ownerCollider, bananaCollider;
    static Player human;
    static Vector3 initial;
    static Vector3 initialForward;
    static float furthestBack;
    static float next;
    static int stage, checkpoints;
    static bool errors;
    static string evidence;
    static RivalDefectPlayChecks()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += (text, stack, type) =>
        { if (SessionState.GetInt(Key,0)==1 && (type==LogType.Exception || type==LogType.Error)) errors=true; };
    }
    public static void Run()
    {
        // Archived driving aids, not used by the game any more.
        System.Environment.SetEnvironmentVariable("LEGACY_ASSISTS", "1");
        SessionState.SetInt(Key,1);
        SessionState.SetString(Key+"deadline",DateTime.UtcNow.AddMinutes(4).Ticks.ToString());
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying=true;
    }
    static void Require(bool condition,string message)
    { if (!condition) throw new Exception(message); }
    static void Field(string name,object value) => typeof(MooMooRival).GetField(name,Private).SetValue(rival,value);
    static bool Reverse() => (bool)typeof(MooMooRival).GetMethod("HandleReverseRecovery",Private).Invoke(rival,null);
    static void Tick()
    {
        int state=SessionState.GetInt(Key,0);
        if(state==0)return;
        if(state==2 && !EditorApplication.isPlayingOrWillChangePlaymode)
        { SessionState.SetInt(Key,0);EditorApplication.Exit(SessionState.GetBool(Key+"pass",false)?0:1);return; }
        if(state!=1)return;
        if(DateTime.UtcNow.Ticks>long.Parse(SessionState.GetString(Key+"deadline","0"))) { End(false,"timeout");return; }
        if(!EditorApplication.isPlaying)return;
        Time.timeScale=5;Time.captureFramerate=60;AudioListener.volume=0;Application.targetFrameRate=-1;
        if(!RACE_MANAGER.RACE_STARTED)return;
        try
        {
            if(stage==0)
            {
                rival=Object.FindAnyObjectByType<MooMooRival>();kart=rival.GetComponent<Player>();body=kart.GetComponent<Rigidbody>();
                rival.enabled=false;kart.enabled=false;body.linearVelocity=Vector3.zero;body.isKinematic=true;
                human=GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
                human.enabled=false;human.GetComponent<Rigidbody>().isKinematic=true;
                human.transform.position+=human.transform.right*50;
                banana=Object.Instantiate(kart.GetComponent<ItemManager>().banana,kart.transform.position-kart.transform.forward*2,Quaternion.identity).GetComponent<Banana>();
                banana.SetOwner(kart.gameObject);
                ownerCollider=kart.GetComponentsInChildren<Collider>().First(c=>c.enabled && !c.isTrigger);
                bananaCollider=banana.GetComponent<Collider>();
                Require(Physics.GetIgnoreCollision(ownerCollider,bananaCollider),"Thrower not protected at spawn");
                Require(!Physics.GetIgnoreCollision(human.GetComponent<Collider>(),bananaCollider),"Opponent incorrectly immune");
                next=Time.time+1;stage=1;return;
            }
            if(stage==1 && Time.time>=next)
            {
                Require(Physics.GetIgnoreCollision(ownerCollider,bananaCollider),"Protection ended while thrower still overlaps");
                banana.transform.position=kart.transform.position-kart.transform.forward*12;
                Physics.SyncTransforms();next=Time.time+.15f;stage=2;return;
            }
            if(stage==2 && Time.time>=next)
            {
                Require(!Physics.GetIgnoreCollision(ownerCollider,bananaCollider),"Thrower remained permanently immune");
                evidence="Banana: spawn protection, opponent vulnerable, owner collisions restored after separation: PASS\n";
                Object.Destroy(banana.gameObject);
                kart.GetComponent<ItemManager>().isBullet=true;
                banana=Object.Instantiate(kart.GetComponent<ItemManager>().banana,kart.transform.position,Quaternion.identity).GetComponent<Banana>();
                banana.SetOwner(human.gameObject);
                Physics.SyncTransforms();next=Time.time+.25f;stage=4;return;
            }
            if(stage==4 && Time.time>=next)
            {
                Require(kart && !banana,"Bullet/banana collision destroyed the kart or failed to destroy the hazard");
                kart.GetComponent<ItemManager>().isBullet=false;
                evidence+="Bullet collision: banana destroyed, kart preserved: PASS\n";
                initial=body.position;checkpoints=kart.GetComponent<TrackProgress>().CheckpointsPassed;
                initialForward=kart.transform.forward;furthestBack=0;
                body.isKinematic=false;kart.enabled=true;kart.grounded=true;kart.currentspeed=0;
                Field("stuckTime",1.3f);Field("stillTime",1.1f);Field("nextReverse",0f);
                var rearWall=GameObject.CreatePrimitive(PrimitiveType.Cube);
                rearWall.name="Recovery test rear wall";rearWall.tag="fence";
                rearWall.transform.SetPositionAndRotation(body.position-kart.transform.forward*6+Vector3.up,kart.transform.rotation);
                rearWall.transform.localScale=new Vector3(8,5,.5f);
                Physics.SyncTransforms();Require(!Reverse(),"Recovery reversed into a rear obstacle");
                rearWall.SetActive(false);Object.Destroy(rearWall);
                var frontWall=GameObject.CreatePrimitive(PrimitiveType.Cube);
                frontWall.name="Recovery test front wall";frontWall.tag="fence";
                frontWall.transform.SetPositionAndRotation(body.position+kart.transform.forward*.7f+Vector3.up,kart.transform.rotation);
                frontWall.transform.localScale=new Vector3(8,5,.2f);
                Physics.SyncTransforms();Require(Reverse(),"Safe stationary recovery did not start");
                Require(kart.Controls.Brake>0 && kart.Controls.Throttle==0,"Recovery did not command reverse");
                rival.enabled=true;
                next=Time.time+2;stage=3;return;
            }
            if(stage==3)
            {
                furthestBack=Mathf.Max(furthestBack,Vector3.Dot(initial-body.position,initialForward));
                if(!rival.IsReversing)
                {
                    Require(furthestBack>1 && furthestBack<8,"Reverse displacement did not stay inside the verified corridor");
                    Require(rival.ReverseRecoveries==1 && rival.RecoveryCount==0,"Reverse recovery teleported");
                    Require(checkpoints==kart.GetComponent<TrackProgress>().CheckpointsPassed,"Recovery advanced checkpoints");
                    rival.enabled=false;kart.Controls.SetRaceActions(0,0,false);kart.enabled=false;body.linearVelocity=Vector3.zero;body.isKinematic=true;
                    evidence+="Recovery: bounded backwards displacement, braking at end, no teleport, no checkpoint credit: PASS\n";
                    End(!errors,"completed");return;
                }
                Require(Time.time<next,"Reverse motor did not move the kart backwards");
            }
        }
        catch(Exception error) { End(false,error.ToString()); }
    }
    static void End(bool pass,string reason)
    {
        Directory.CreateDirectory("Training/Reports");
        File.WriteAllText("Training/Reports/defect-functional-checks.txt",evidence+$"DEFECT CHECK pass={pass}, exceptions={errors}, reason={reason}\n");
        Debug.Log("DEFECT CHECK pass="+pass+" reason="+reason);
        SessionState.SetBool(Key+"pass",pass);SessionState.SetInt(Key,2);EditorApplication.isPlaying=false;
    }
}
