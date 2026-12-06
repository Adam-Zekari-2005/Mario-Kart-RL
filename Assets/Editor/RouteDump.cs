using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Diagnostic: writes the bot road paths, ramps and boost panels of Moo Moo Meadows to Training/Results/route-dump.txt.
public static class RouteDump
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        var text = new StringBuilder();
        var paths = GameObject.Find("AI PATHS");
        for (int p = 0; p < paths.transform.childCount; p++)
        {
            var path = paths.transform.GetChild(p);
            text.AppendLine($"PATH {p} {path.name} nodes={path.childCount}");
            for (int i = 0; i < path.childCount; i++)
            {
                var v = path.GetChild(i).position;
                text.AppendLine($"  {i} {v.x:F1} {v.y:F1} {v.z:F1}");
            }
        }
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.CompareTag("GliderPanel") || c.CompareTag("TrickCollider") || c.CompareTag("GliderPanelFly"))
            {
                var b = c.bounds;
                text.AppendLine($"{c.tag} {c.name} center={b.center.x:F1} {b.center.y:F1} {b.center.z:F1} size={b.size.x:F1} {b.size.y:F1} {b.size.z:F1}");
            }
        var cps = GameObject.FindGameObjectWithTag("Player").GetComponent<LapCounter>().checkpoints;
        for (int i = 0; i < cps.childCount; i++)
        { var v = cps.GetChild(i).position; text.AppendLine($"CP {i} {v.x:F1} {v.y:F1} {v.z:F1}"); }
        File.WriteAllText("Training/Results/route-dump.txt", text.ToString());
        EditorApplication.Exit(0);
    }
}
