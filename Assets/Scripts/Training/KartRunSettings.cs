using System;
using UnityEngine;

public static class KartRunSettings
{
    public static string Mode => Argument("kart-mode", "train");
    public static string Run => Argument("kart-run", "local");
    public static int BaseSeed => (int.TryParse(Argument("kart-seed", "42"), out var value) ? value : 42) + 100000 * Worker;
    // Parallel training workers get their own seeds and result files; evaluations always use worker 0.
    public static int Worker => Mode == "train" && int.TryParse(Argument("kart-base-port", "0"), out var first) && first > 0 ? Math.Max(0, Port - first) : 0;
    static int Port
    {
        get
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--mlagents-port");
            return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var port) ? port : 0;
        }
    }
    public static string WorkerFile(string path) => Worker == 0 ? path :
        System.IO.Path.ChangeExtension(path, "worker" + Worker + System.IO.Path.GetExtension(path));
    public static int Limit => int.TryParse(Argument("kart-episodes", "0"), out var value) ? value : 0;
    public static int Episodes;
    public static bool StopRequested;
    public static int TotalDecisions;
    public static int Seed => BaseSeed + Episodes;
    public static string Argument(string name, string fallback)
    {
        string prefix = "--" + name + "=";
        foreach (string arg in Environment.GetCommandLineArgs())
            if (arg.StartsWith(prefix, StringComparison.Ordinal)) return arg.Substring(prefix.Length);
        string environmentName = name.Replace('-', '_').ToUpperInvariant();
        return Environment.GetEnvironmentVariable(environmentName) ?? fallback;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Episodes = TotalDecisions = 0; StopRequested = false; }
}
