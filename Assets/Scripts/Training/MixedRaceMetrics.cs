using System;
using System.Globalization;
using System.IO;
using UnityEngine;

// Records the actual policy-controlled kart, including failures and sector bottlenecks.
public sealed class MixedRaceMetrics : MonoBehaviour
{
    Player kart;
    LapCounter laps;
    TrackProgress progress;
    KartEpisode episode;
    float elapsed, grass, stopped, braking, speedSum, nextImpact;
    int impacts, trial, seed;
    bool saved;
    float nextStopSample;
    float[] sectorTime, sectorGrass, sectorSpeed;
    public static event Action<string> Saved;
    void Start()
    {
        trial=MixedRaceEvaluation.Enabled?MixedRaceEvaluation.Trial:KartRunSettings.Episodes;seed=KartRunSettings.BaseSeed+trial;
        kart=GetComponent<Player>();laps=GetComponent<LapCounter>();progress=GetComponent<TrackProgress>();
        episode=GetComponent<KartEpisode>();
        if(episode)episode.EpisodeFinished+=EpisodeEnded;
        int n=laps.checkpoints.childCount;
        sectorTime=new float[n];sectorGrass=new float[n];sectorSpeed=new float[n];
    }
    void EpisodeEnded(KartEpisode result) { Save(result.LastReason); }
    void OnDestroy() { if(episode)episode.EpisodeFinished-=EpisodeEnded; }
    void LateUpdate()
    {
        if(saved||!RACE_MANAGER.RACE_STARTED||!progress.IsReady)return;
        float dt=Time.deltaTime, speed=GetComponent<Rigidbody>().linearVelocity.magnitude;
        elapsed+=dt;speedSum+=speed*dt;
        bool onGrass=KartEpisode.IsOnGrass(transform);
        if(onGrass)grass+=dt;
        if(speed<2)stopped+=dt;
        if(speed<2 && elapsed>2 && elapsed>=nextStopSample)
        {
            nextStopSample=elapsed+1;
            RecordStop(speed);
        }
        if(kart.Controls.Throttle<.2f)braking+=dt;
        int sector=Mathf.Clamp(progress.NextCheckpoint,0,sectorTime.Length-1);
        sectorTime[sector]+=dt;sectorSpeed[sector]+=speed*dt;if(onGrass)sectorGrass[sector]+=dt;
        if(episode)return; // EpisodeFinished records training failures before scene reset.
        if(laps.endPosition>0)Save("finished");
        else if(RACE_MANAGER.RACE_COMPLETED)Save("human_finished");
        else if(elapsed>=300)Save("timeout");
    }
    void OnCollisionEnter(Collision hit)
    {
        if(!RACE_MANAGER.RACE_STARTED||Time.time<nextImpact)return;
        foreach(var contact in hit.contacts)
            if(Mathf.Abs(Vector3.Dot(contact.normal,transform.up))<.5f&&Mathf.Abs(Vector3.Dot(hit.relativeVelocity,contact.normal))>2)
            {impacts++;nextImpact=Time.time+.75f;break;}
    }
    void RecordStop(float speed)
    {
        string output=Path.ChangeExtension(KartRunSettings.WorkerFile(KartRunSettings.Argument("mixed-output","Training/Results/mixed-races.csv")),"stops.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        if(!File.Exists(output))File.WriteAllText(output,"run,trial,seconds,sector,speed,throttle,steering,grounded,hit_banana,hit_shell,bullet,race_completed,x,y,z,obstacle"+Environment.NewLine);
        string obstacle="none";float nearest=5;
        foreach(var hit in Physics.RaycastAll(transform.position+transform.up,transform.forward,5,~0,QueryTriggerInteraction.Ignore))
            if(!hit.transform.IsChildOf(transform)&&hit.distance<nearest)
            {nearest=hit.distance;obstacle=hit.collider.name.Replace(",","_");}
        string F(float value)=>value.ToString("F4",CultureInfo.InvariantCulture);
        var position=transform.position;
        File.AppendAllText(output,string.Join(",",KartRunSettings.Run.Replace(",","_"),trial,F(elapsed),progress.NextCheckpoint,
            F(speed),F(kart.Controls.Throttle),F(kart.Controls.GetAxis("Horizontal")),kart.grounded,kart.HitByBanana_,kart.HitByShell_,
            GetComponent<ItemManager>().isBullet,RACE_MANAGER.RACE_COMPLETED,F(position.x),F(position.y),F(position.z),obstacle)+Environment.NewLine);
    }
    void Save(string reason)
    {
        if(saved)return;saved=true;
        var race=FindAnyObjectByType<RACE_MANAGER>();race.calculateRacerPosition();
        bool complete=laps.endPosition>0||progress.CompletedLaps>=3;
        int rank=laps.endPosition;
        if(complete && rank==0) { laps.RecordFinish();rank=laps.endPosition; }
        string output=KartRunSettings.WorkerFile(KartRunSettings.Argument("mixed-output","Training/Results/mixed-races.csv"));
        string folder=Path.GetDirectoryName(Path.GetFullPath(output));Directory.CreateDirectory(folder);
        string F(float n)=>n.ToString("F4",CultureInfo.InvariantCulture);
        string run=KartRunSettings.Run.Replace(",","_");
        if(!File.Exists(output))File.WriteAllText(output,"utc,run,trial,seed,policy,reason,finished,finish_rank,field_size,seconds,mean_speed,grass_seconds,stationary_seconds,low_throttle_seconds,collisions,checkpoints"+Environment.NewLine);
        // Explicit newlines keep these files directly readable by spreadsheet tools.
        string row=string.Join(",",DateTime.UtcNow.ToString("O"),run,trial,
            seed,
            "ppo_no_trajectory_supervisor",reason.Replace(","," "),complete?1:0,rank,race.lapCounters.Count,
            F(elapsed),F(speedSum/Mathf.Max(.001f,elapsed)),F(grass),F(stopped),F(braking),impacts,progress.CheckpointsPassed);
        File.AppendAllText(output,row+Environment.NewLine);
        string sectors=Path.ChangeExtension(output,"sectors.csv");
        if(!File.Exists(sectors))File.WriteAllText(sectors,"run,trial,sector,seconds,mean_speed,grass_seconds"+Environment.NewLine);
        for(int i=0;i<sectorTime.Length;i++)File.AppendAllText(sectors,string.Join(",",run,trial,i,
            F(sectorTime[i]),F(sectorSpeed[i]/Mathf.Max(.001f,sectorTime[i])),F(sectorGrass[i]))+Environment.NewLine);
        Debug.Log("MIXED RESULT "+row);

        Saved?.Invoke(reason);
    }
}
