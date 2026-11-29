using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Integration checks against the live controllers; no model or training changes.
[InitializeOnLoad]
public static class KartBoostCheck
{
    const string Key = "KartBoostCheck";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static KartBoostCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        EditorApplication.isPlaying = true;
    }
    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || !RACE_MANAGER.RACE_STARTED) return;
        SessionState.SetBool(Key, false);
        try
        {
            var human = GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
            var rival = Object.FindAnyObjectByType<MooMooRival>().GetComponent<Player>();
            var panel = GameObject.Find("BoostPanel").GetComponent<Collider>();
            Require(panel.CompareTag("GliderPanel"), "Wrong boost panel fixture");
            foreach (var kart in new[] { human, rival })
            {
                kart.Boost_time = 0;
                var callback = (IEnumerator)typeof(Player).GetMethod("OnTriggerExit", Private).Invoke(kart, new object[] { panel });
                callback.MoveNext();
                Require(kart.Boost && Mathf.Approximately(kart.Boost_time, 2), kart.name + ": panel boost missing");
                Debug.Log("BOOST CHECK panel=" + kart.name + " passed=True");
            }
            // Exercise the policy's actual input adapter and shared drift-release code.
            var drift = typeof(Player).GetMethod("Drift", Private);
            var charge = typeof(Player).GetField("Drift_time", Private);
            float[] charges = { 0, 1.49f, 1.5f, 3.9f, 4, 7 };
            float[] durations = { 0, 0, .75f, .75f, 1.5f, 2.5f };
            for (int i = 0; i < charges.Length; i++)
            {
                rival.stopDrift();
                rival.currentspeed = 60;
                rival.Boost_time = 0;
                rival.Controls.SetRaceActions(.5f, 1, true);
                rival.Controls.BeginPhysicsStep();
                charge.SetValue(rival, charges[i]);
                rival.Controls.SetRaceActions(.5f, 1, false);
                rival.Controls.BeginPhysicsStep();
                Require(rival.Controls.GetKeyUp(KeyCode.V), "Policy drift release not propagated");
                drift.Invoke(rival, null);
                Require(Mathf.Approximately(rival.Boost_time, durations[i]), "Wrong mini-turbo at charge " + charges[i]);
                Require(rival.DriftCharge == 0, "Charge was not consumed");
                Debug.Log("BOOST CHECK drift charge=" + charges[i] + " duration=" + rival.Boost_time + " passed=True");
            }
            // Accumulate a charge through the real drift method, rather than just testing thresholds.
            rival.Boost_time = 0;
            rival.grounded = true;
            rival.GLIDER_FLY = rival.JUMP_PANEL = false;
            rival.Controls.SetRaceActions(.5f, 1, true);
            rival.Controls.BeginPhysicsStep();
            int count = Mathf.CeilToInt(1.6f / Time.deltaTime);
            for (int i = 0; i < count; i++) drift.Invoke(rival, null);
            Require(rival.DriftCharge >= .25f, "Autonomous drift did not charge");
            rival.Controls.SetRaceActions(.5f, 1, false);
            rival.Controls.BeginPhysicsStep();
            drift.Invoke(rival, null);
            Require(rival.Boost_time >= .75f, "Charged autonomous drift did not boost");
            Debug.Log("BOOST CHECK autonomous charge and release passed=True");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }
}
