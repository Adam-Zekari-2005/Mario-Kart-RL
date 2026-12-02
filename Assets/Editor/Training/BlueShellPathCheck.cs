using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class BlueShellPathCheck
{
    public static void VerifyAndBuild()
    {
        Run();
        MixedRaceTools.BuildCompetition();
    }

    public static void Run()
    {
        var root = new GameObject("Blue shell regression");
        try
        {
            var shell = root.AddComponent<BlueShell>();
            shell.enabled = false;
            var route = new GameObject("Test route").transform;
            route.SetParent(root.transform);
            for (int i = 0; i < 3; i++)
                new GameObject("Node " + i, typeof(BoxCollider)).transform.SetParent(route);
            var trigger = typeof(BlueShell).GetMethod("OnTriggerEnter", BindingFlags.Instance | BindingFlags.NonPublic);
            var first = route.GetChild(0).GetComponent<Collider>();
            // Before Start: no path must not cause an exception.
            trigger.Invoke(shell, new object[] { first });
            shell.path = route;
            shell.current_node = route.childCount;
            trigger.Invoke(shell, new object[] { first });
            if (shell.current_node != 1) throw new Exception("Launch at last node did not wrap");
            shell.current_node = 2;
            trigger.Invoke(shell, new object[] { route.GetChild(2).GetComponent<Collider>() });
            if (shell.current_node != 0) throw new Exception("Normal lap did not wrap");
            shell.current_node = 50;
            trigger.Invoke(shell, new object[] { first });
            if (shell.current_node != 2) throw new Exception("Shorter path switch was not normalized");
            shell.path = new GameObject("Empty route").transform;
            shell.path.SetParent(root.transform);
            trigger.Invoke(shell, new object[] { first });
            Debug.Log("BLUE SHELL path bounds regression PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
}
