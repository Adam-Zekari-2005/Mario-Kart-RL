using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class RaceRosterCheck
{
    const string Key = "RaceRosterCheck";
    static float start = -1, finishedAt = -1;
    static int nextReport;
    static bool errors;
    static MooMooRival[] rivals;
    static RaceRosterCheck() { EditorApplication.update += Tick; Application.logMessageReceived += Log; }
    static void Log(string message, string stack, LogType type)
    { if (SessionState.GetBool(Key, false) && (type == LogType.Error || type == LogType.Exception)) errors = true; }
    public static void Run()
    {
        SessionState.SetBool(Key, true);
        Environment.SetEnvironmentVariable("RACE_OPPONENTS", "7"); // full grid; the game menu defaults to 1V1
        SessionState.SetString(Key + "deadline", DateTime.UtcNow.AddMinutes(12).Ticks.ToString());
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying = true;
    }
    static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Capture(Camera camera, string name)
    {
        Directory.CreateDirectory("../Tools/RosterPreviews");
        MigrationAudit.Capture(camera, "../Tools/RosterPreviews/" + name + ".png");
    }
    static void Tick()
    {
        if (!SessionState.GetBool(Key, false)) return;
        try
        {
            if (DateTime.UtcNow.Ticks > long.Parse(SessionState.GetString(Key + "deadline", "0"))) throw new Exception("Roster check timed out");
            if (!EditorApplication.isPlaying || !RACE_MANAGER.RACE_STARTED) return;
            var race = Object.FindAnyObjectByType<RACE_MANAGER>();
            var human = GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
            if (start < 0)
            {
                rivals = Object.FindObjectsByType<MooMooRival>(FindObjectsSortMode.None);
                Require(rivals.Length == 7 && race.lapCounters.Count == 8, "Expected Mario and seven AI drivers");
                Require(rivals.Select(r => r.GetComponent<RacerIdentity>().displayName).Distinct().Count() == 7, "Duplicate characters");
                Require(race.lapCounters.Select(p => p.GetComponent<Minimap>().playerInMap).Distinct().Count() == 8, "Shared minimap markers");
                Require(rivals.Select(r => r.GetComponent<Minimap>().playerInMap.GetChild(0).GetComponent<Image>().sprite).Distinct().Count() == 7, "Duplicate icons");
                foreach (var racer in race.lapCounters)
                {
                    Require(Physics.Raycast(racer.transform.position + Vector3.up, Vector3.down, out var hit, 4, human.mask, QueryTriggerInteraction.Ignore) && hit.collider.CompareTag("Ground"), "Grid off road: " + racer.name);
                    foreach (var other in race.lapCounters.Where(p => p != racer))
                        Require(Vector3.Distance(racer.transform.position, other.transform.position) > 4, "Overlapping grid slots");
                }
                var photo = new GameObject("Roster audit camera").AddComponent<Camera>();
                photo.CopyFrom(race.FrontCam.GetComponent<Camera>()); photo.enabled = false;
                Vector3 center = race.lapCounters.Aggregate(Vector3.zero, (sum, p) => sum + p.transform.position) / 8;
                photo.transform.position = center + human.transform.forward * 35 + human.transform.right * 25 + Vector3.up * 28;
                photo.transform.LookAt(center + Vector3.up); Capture(photo, "Grid");
                foreach (var rival in rivals)
                {
                    photo.transform.position = rival.transform.position + rival.transform.forward * 7 + rival.transform.right * 5 + Vector3.up * 3;
                    photo.transform.LookAt(rival.transform.position + Vector3.up * 1.2f); Capture(photo, rival.GetComponent<RacerIdentity>().displayName);
                }
                Object.Destroy(photo.gameObject);
                if (Environment.GetCommandLineArgs().Contains("--roster-visual-only"))
                { SessionState.SetBool(Key, false); EditorApplication.Exit(0); return; }
                start = Time.time; Time.timeScale = 3;
                Debug.Log("ROSTER GRID passed=True count=8 names=" + string.Join(",", rivals.Select(r => r.GetComponent<RacerIdentity>().displayName)));
            }
            float elapsed = Time.time - start;
            if (elapsed >= nextReport)
            {
                nextReport += 30;
                Debug.Log("ROSTER PROGRESS t=" + elapsed.ToString("F0") + " " + string.Join(";", rivals.Select(r => r.GetComponent<RacerIdentity>().displayName + ":" + r.GetComponent<TrackProgress>().CompletedLaps + " laps, recoveries=" + r.RecoveryCount)));
            }
            if (finishedAt < 0 && rivals.All(r => !r.enabled))
            {
                Require(rivals.All(r => r.GetComponent<TrackProgress>().CompletedLaps == 3), "A rival stopped before three laps");
                Require(rivals.Select(r => r.GetComponent<LapCounter>().endPosition).OrderBy(p => p).SequenceEqual(Enumerable.Range(1, 7)), "Finish places must be unique 1 to 7: " + string.Join(",", rivals.Select(r => r.name + "=" + r.GetComponent<LapCounter>().endPosition)));
                var lap = human.GetComponent<LapCounter>(); lap.LAPCOUNT = race.MAXLAPS;
                for (int i = 0; i < lap.checkpointsVisited.Length; i++) lap.checkpointsVisited[i] = true;
                var finish = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).First(c => c.CompareTag("NextLapCollider"));
                lap.SendMessage("OnTriggerEnter", finish); race.calculateRacerPosition();
                Require(lap.endPosition == 8, "Mario should finish eighth in this fixture");
                race.resultsUI.gameObject.SetActive(true); race.resultsUI.createResults(race.sortedRacers);
                var names = Enumerable.Range(0, 8).Select(i => race.resultsUI.transform.GetChild(i).GetChild(2).GetComponent<Text>().text).ToArray();
                Require(names.Distinct().Count() == 8 && names.Contains("Mario") && names.Contains("Peach"), "Invalid results names");
                Debug.Log("ROSTER RESULTS " + string.Join(",", names));
                finishedAt = Time.time;
            }
            if (finishedAt >= 0 && Time.time - finishedAt > 2)
            {
                Capture(race.FrontCam.GetComponent<Camera>(), "Results");
                Require(!errors, "Unity reported runtime errors");
                Debug.Log("ROSTER CHECK passed=True allSevenFinished=True");
                SessionState.SetBool(Key, false); EditorApplication.Exit(0);
            }
            else if (elapsed > 360) throw new Exception("Not all rivals finished within six simulated minutes");
        }
        catch (Exception error)
        {
            Debug.LogException(error); SessionState.SetBool(Key, false); EditorApplication.Exit(1);
        }
    }
}

