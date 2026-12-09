using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Records a played race (kart poses, animated parts, thrown items) and replays it after the finish
// with TV cameras and a view of the whole map. Viewing only: nothing here drives a kart during the race.
[DefaultExecutionOrder(10001)]
public sealed class RaceReplay : MonoBehaviour
{
    const float Step = 1f / 30;          // recording rate
    const float MaxLength = 15 * 60;     // safety cap (seconds)

    // ---------------------------------------------------------------- recorded data
    sealed class Track   // one transform, keyed only when it moves
    {
        public Transform t;
        public readonly List<float> time = new List<float>();
        public readonly List<Vector3> pos = new List<Vector3>(), scale = new List<Vector3>();
        public readonly List<Quaternion> rot = new List<Quaternion>();
        float lastSample = -1;
        public int cursor;
        public void Sample(float now)
        {
            Vector3 p = t.localPosition, s = t.localScale; Quaternion r = t.localRotation;
            int n = time.Count;
            if (n > 0 && (pos[n - 1] - p).sqrMagnitude < 1e-8f && Quaternion.Angle(rot[n - 1], r) < .02f && (scale[n - 1] - s).sqrMagnitude < 1e-8f)
            { lastSample = now; return; }
            // still since the last key: close the still period so interpolation does not drift
            if (n > 0 && lastSample > time[n - 1]) { time.Add(lastSample); pos.Add(pos[n - 1]); rot.Add(rot[n - 1]); scale.Add(scale[n - 1]); }
            time.Add(now); pos.Add(p); rot.Add(r); scale.Add(s); lastSample = now;
        }
        public void Apply(float at)
        {
            if (!t || time.Count == 0) return;
            int i = Seek(time, at, ref cursor);
            if (i < 0) { t.localPosition = pos[0]; t.localRotation = rot[0]; t.localScale = scale[0]; return; }
            if (i >= time.Count - 1) { int l = time.Count - 1; t.localPosition = pos[l]; t.localRotation = rot[l]; t.localScale = scale[l]; return; }
            float k = Mathf.InverseLerp(time[i], time[i + 1], at);
            t.localPosition = Vector3.Lerp(pos[i], pos[i + 1], k);
            t.localRotation = Quaternion.Slerp(rot[i], rot[i + 1], k);
            t.localScale = Vector3.Lerp(scale[i], scale[i + 1], k);
        }
    }

    sealed class Flag    // an on/off state (object active, renderer shown, particles emitting)
    {
        public System.Func<bool> read; public System.Action<bool> write;
        readonly List<float> time = new List<float>(); readonly List<bool> value = new List<bool>();
        int cursor; bool applied; bool hasApplied;
        public void Sample(float now)
        {
            bool v = read();
            if (value.Count == 0 || value[value.Count - 1] != v) { time.Add(now); value.Add(v); }
        }
        public void Apply(float at)
        {
            if (value.Count == 0) return;
            int i = Mathf.Max(0, Seek(time, at, ref cursor));
            bool v = value[i];
            if (hasApplied && v == applied) return;
            applied = v; hasApplied = true;
            try { write(v); } catch (MissingReferenceException) { }
        }
    }

    sealed class Item    // a thrown item, replayed by a mesh-only copy
    {
        public GameObject source, proxy;
        public readonly List<float> time = new List<float>();
        public readonly List<Vector3> pos = new List<Vector3>(), scale = new List<Vector3>();
        public readonly List<Quaternion> rot = new List<Quaternion>();
        public int cursor;
    }

    sealed class Racer
    {
        public GameObject root; public string label; public Color color;
        public bool human, ppo;
        public readonly List<int> position = new List<int>(), lap = new List<int>();
        public LapCounter laps;
    }

    readonly List<Track> tracks = new List<Track>();
    readonly List<Flag> flags = new List<Flag>();
    readonly List<Item> items = new List<Item>();
    readonly Dictionary<GameObject, Item> itemOf = new Dictionary<GameObject, Item>();
    readonly List<Racer> racers = new List<Racer>();
    readonly List<float> samples = new List<float>();
    RACE_MANAGER race;
    float clock, nextSample, raceStart = -1;
    bool recording;
    Transform proxies;
    Vector3[] route;

    // ---------------------------------------------------------------- replay state
    public static bool Playing { get; private set; }
    Camera view;
    float replayTime, speed = 1;
    bool paused, hideInfo;
    int follow, mode, shownMode = -1, shownFollow = -1, tvNode = -1;
    Vector3 tvPos;
    float autoSwitch;
    int autoStyle;
    static readonly string[] ModeNames = { "Auto", "TV", "Poursuite", "Drone", "Hélico", "Carte" };
    static readonly float[] Speeds = { .25f, .5f, 1, 2 };
    int speedIndex = 2;
    readonly List<Camera> restoreCameras = new List<Camera>();
    readonly List<AudioListener> restoreListeners = new List<AudioListener>();
    readonly List<GameObject> restoreUI = new List<GameObject>();
    readonly List<Renderer> restoreScreens = new List<Renderer>();
    GUIStyle small, bold, big;
    Texture2D white;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        Playing = false;
        if (scene.name != "MooMooMeadows" || Application.isBatchMode || MooMooRival.LearningSession) return;
        if (KartRunSettings.Argument("kart-spectator", "0") == "1" || KartRunSettings.Argument("duel-test", "0") == "1") return;
        if (MixedRaceEvaluation.Enabled) return;
        new GameObject("Replay de la course").AddComponent<RaceReplay>();
    }

    IEnumerator Start()
    {
        yield return null; yield return null; // rivals and bots are spawned while the scene loads
        race = FindAnyObjectByType<RACE_MANAGER>();
        if (!race) { enabled = false; yield break; }
        proxies = new GameObject("Replay - objets").transform;
        var paths = GameObject.Find("AI PATHS");
        if (paths && paths.transform.childCount > 0)
        {
            var path = paths.transform.GetChild(0);
            route = new Vector3[path.childCount];
            for (int i = 0; i < route.Length; i++) route[i] = path.GetChild(i).position;
        }
        foreach (var counter in race.lapCounters)
        {
            if (!counter) continue;
            var go = counter.gameObject;
            var r = new Racer { root = go, laps = counter, human = go.CompareTag("Player"), ppo = go.GetComponent<MooMooRival>() };
            r.label = r.human ? "Vous" : r.ppo ? "Luigi (PPO)" : go.name;
            r.color = r.human ? new Color(1, .82f, .2f) : r.ppo ? new Color(.3f, 1, .45f) : Color.white;
            racers.Add(r);
            Watch(go.transform);
        }
        if (racers.Count == 0) { enabled = false; yield break; }
        follow = Mathf.Max(0, racers.FindIndex(r => r.ppo));
        recording = true;
    }

    void Watch(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            tracks.Add(new Track { t = t });
            if (t != root) { var go = t.gameObject; flags.Add(new Flag { read = () => go && go.activeSelf, write = v => { if (go) go.SetActive(v); } }); }
        }
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            var r = renderer;
            if (r is ParticleSystemRenderer) continue;
            flags.Add(new Flag { read = () => r && r.enabled, write = v => { if (r) r.enabled = v; } });
        }
        foreach (var system in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            var ps = system;
            flags.Add(new Flag
            {
                read = () => ps && ps.isEmitting,
                write = v => { if (!ps) return; if (v) { if (!ps.isEmitting) ps.Play(false); } else if (ps.isEmitting) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting); }
            });
        }
    }

    // ---------------------------------------------------------------- recording
    void LateUpdate()
    {
        // checked before sampling: R also asks the assist to put the kart back on the road
        if (!Playing && (recording || replayAgain) && RACE_MANAGER.RACE_COMPLETED && samples.Count > 0 && Pressed(KeyCode.R, p => p.buttonNorth))
        { BeginReplay(); return; }
        if (recording) Record();
        if (Playing) DriveReplay();
    }

    void Record()
    {
        if (Time.deltaTime <= 0) return; // pause menu
        clock += Time.deltaTime;
        if (raceStart < 0 && RACE_MANAGER.RACE_STARTED) raceStart = clock;
        if (clock < nextSample) return;
        nextSample = clock + Step;
        if (clock > MaxLength) { recording = false; return; }
        samples.Add(clock);
        foreach (var t in tracks) if (t.t) t.Sample(clock);
        foreach (var f in flags) f.Sample(clock);
        foreach (var r in racers) { r.position.Add(r.laps ? r.laps.Position : 0); r.lap.Add(r.laps ? r.laps.LAPCOUNT : 0); }
        SampleItems<GreenShell>(); SampleItems<RedShell>(); SampleItems<BlueShell>(); SampleItems<Banana>(); SampleItems<Bobomb>();
    }

    void SampleItems<T>() where T : MonoBehaviour
    {
        foreach (var component in FindObjectsByType<T>())
        {
            var go = component.gameObject;
            if (!go.activeInHierarchy) continue;
            bool shown = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) if (r.enabled) { shown = true; break; }
            if (!shown) continue;
            if (!itemOf.TryGetValue(go, out var item))
            {
                item = new Item { source = go, proxy = Proxy(go) };
                itemOf[go] = item; items.Add(item);
            }
            var t = go.transform;
            item.time.Add(clock); item.pos.Add(t.position); item.rot.Add(t.rotation); item.scale.Add(t.lossyScale);
        }
    }

    // Mesh-only copy: no script, collider or physics, so it cannot touch the race.
    GameObject Proxy(GameObject source)
    {
        var root = new GameObject("Replay " + source.name);
        root.transform.SetParent(proxies, false);
        var toLocal = source.transform.worldToLocalMatrix;
        foreach (var r in source.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh : r is MeshRenderer && r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (!mesh) continue;
            var part = new GameObject(r.name);
            part.transform.SetParent(root.transform, false);
            var m = toLocal * r.transform.localToWorldMatrix;
            part.transform.localPosition = m.GetColumn(3);
            part.transform.localRotation = m.rotation;
            part.transform.localScale = m.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
        }
        root.SetActive(false);
        return root;
    }

    // ---------------------------------------------------------------- replay
    void BeginReplay()
    {
        recording = false;
        Playing = true;
        // Freeze the race: scripts, animators and physics off; the recording now moves everything.
        foreach (var r in racers)
        {
            if (!r.root) continue;
            foreach (var b in r.root.GetComponentsInChildren<MonoBehaviour>(true)) { if (!b) continue; b.StopAllCoroutines(); b.CancelInvoke(); b.enabled = false; }
            foreach (var a in r.root.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var a in r.root.GetComponentsInChildren<Animation>(true)) a.enabled = false;
            foreach (var c in r.root.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var s in r.root.GetComponentsInChildren<AudioSource>(true)) s.Stop();
            foreach (var body in r.root.GetComponentsInChildren<Rigidbody>(true))
            { if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero; body.isKinematic = true; body.interpolation = RigidbodyInterpolation.None; }
        }
        // Items still lying on the track are hidden: their recorded copies are shown instead.
        foreach (var item in items) Hide(item.source);
        foreach (var b in FindObjectsByType<Banana>()) Hide(b.gameObject);
        foreach (var b in FindObjectsByType<GreenShell>()) Hide(b.gameObject);
        foreach (var b in FindObjectsByType<RedShell>()) Hide(b.gameObject);
        foreach (var b in FindObjectsByType<BlueShell>()) Hide(b.gameObject);
        foreach (var b in FindObjectsByType<Bobomb>()) Hide(b.gameObject);

        restoreCameras.Clear(); restoreListeners.Clear(); restoreUI.Clear(); restoreScreens.Clear();
        foreach (var c in FindObjectsByType<Camera>()) if (c.enabled) restoreCameras.Add(c);
        foreach (var l in FindObjectsByType<AudioListener>()) if (l.enabled) { restoreListeners.Add(l); l.enabled = false; }
        foreach (var buffer in FindObjectsByType<GetRes>(FindObjectsInactive.Include))
        { var screen = buffer.GetComponent<Renderer>(); if (screen && screen.enabled) { restoreScreens.Add(screen); screen.enabled = false; } }
        var human = racers.Find(r => r.human);
        var hud = new List<GameObject> { race.CoinCounter, race.LapCounter, race.PositionCounter, race.MiniMap, race.finishUI };
        if (race.resultsUI) hud.Add(race.resultsUI.gameObject);
        if (human != null && human.root.TryGetComponent(out ItemManager humanItems) && humanItems.ItemUI) hud.Add(humanItems.ItemUI);
        foreach (var ui in hud) if (ui && ui.activeSelf) { restoreUI.Add(ui); ui.SetActive(false); }

        var original = race.FrontCam ? race.FrontCam.GetComponent<Camera>() : Camera.main;
        view = new GameObject("Camera replay").AddComponent<Camera>();
        if (original) view.CopyFrom(original);
        view.targetTexture = null; view.rect = new Rect(0, 0, 1, 1); view.depth = 100; view.fieldOfView = 60;
        view.farClipPlane = Mathf.Max(view.farClipPlane, 6000);
        // the occlusion data only covers the track: seen from above (Map), the ground could vanish
        view.useOcclusionCulling = false; view.clearFlags = CameraClearFlags.Skybox;
        view.gameObject.AddComponent<AudioListener>();
        replayTime = Mathf.Max(0, (raceStart > 0 ? raceStart : 0) - 1);
        speedIndex = 2; speed = 1; paused = false; shownMode = -1;
    }

    static void Hide(GameObject go)
    {
        if (!go) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
    }

    void EndReplay()
    {
        Apply(samples.Count > 0 ? samples[samples.Count - 1] : 0);
        foreach (var item in items) if (item.proxy) item.proxy.SetActive(false);
        if (view) Destroy(view.gameObject);
        foreach (var c in restoreCameras) if (c) c.enabled = true;
        foreach (var l in restoreListeners) if (l) l.enabled = true;
        foreach (var s in restoreScreens) if (s) s.enabled = true;
        foreach (var ui in restoreUI) if (ui) ui.SetActive(true);
        Playing = false;
        recording = false; // the race is over: R replays the same recording again
        replayAgain = true;
    }
    bool replayAgain;

    void DriveReplay()
    {
        if (Pressed(KeyCode.Backspace, p => p.buttonEast)) { EndReplay(); return; }
        if (Pressed(KeyCode.R, p => p.buttonNorth)) replayTime = Mathf.Max(0, raceStart - 1);
        if (Pressed(KeyCode.Space, p => p.buttonWest)) paused = !paused;
        if (Pressed(KeyCode.H, p => p.selectButton)) hideInfo = !hideInfo;
        if (Pressed(KeyCode.C, p => p.rightShoulder)) mode = (mode + 1) % ModeNames.Length;
        if (Pressed(KeyCode.X, p => p.leftShoulder)) mode = (mode + ModeNames.Length - 1) % ModeNames.Length;
        if (Pressed(KeyCode.RightArrow, p => p.dpad.right)) follow = (follow + 1) % racers.Count;
        if (Pressed(KeyCode.LeftArrow, p => p.dpad.left)) follow = (follow + racers.Count - 1) % racers.Count;
        if (Pressed(KeyCode.UpArrow, p => p.dpad.up)) speedIndex = Mathf.Min(Speeds.Length - 1, speedIndex + 1);
        if (Pressed(KeyCode.DownArrow, p => p.dpad.down)) speedIndex = Mathf.Max(0, speedIndex - 1);
        speed = Speeds[speedIndex];
        float end = samples.Count > 0 ? samples[samples.Count - 1] : 0;
        if (!paused && Time.timeScale > 0) replayTime = Mathf.Min(end, replayTime + Time.unscaledDeltaTime * speed);
        Apply(replayTime);
        foreach (var c in FindObjectsByType<Camera>()) if (c != view) c.enabled = false;
        view.enabled = true;
        MoveCamera();
    }

    void Apply(float at)
    {
        foreach (var f in flags) f.Apply(at);
        foreach (var t in tracks) t.Apply(at);
        foreach (var item in items)
        {
            if (!item.proxy) continue;
            int i = Seek(item.time, at, ref item.cursor);
            bool alive = i >= 0 && i < item.time.Count - 1 && item.time[i + 1] - item.time[i] < Step * 3
                         || i == item.time.Count - 1 && at - item.time[i] < Step * 1.5f;
            if (item.proxy.activeSelf != alive) item.proxy.SetActive(alive);
            if (!alive) continue;
            int j = Mathf.Min(i + 1, item.time.Count - 1);
            float k = j == i ? 0 : Mathf.InverseLerp(item.time[i], item.time[j], at);
            var t = item.proxy.transform;
            t.SetPositionAndRotation(Vector3.Lerp(item.pos[i], item.pos[j], k), Quaternion.Slerp(item.rot[i], item.rot[j], k));
            t.localScale = Vector3.Lerp(item.scale[i], item.scale[j], k);
        }
    }

    // ---------------------------------------------------------------- cameras
    void MoveCamera()
    {
        var target = racers[follow].root.transform;
        Vector3 focus = target.position + Vector3.up * 1.5f;
        Vector3 forward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        Quaternion heading = Quaternion.LookRotation(forward.normalized, Vector3.up);
        int style = mode;
        if (mode == 0)
        {   // director: changes angle every few seconds
            autoSwitch -= Time.unscaledDeltaTime * (paused ? 0 : speed);
            if (autoSwitch <= 0) { autoStyle = autoStyle % 4 + 1; autoSwitch = autoStyle == 1 ? 6 : 4; }
            style = autoStyle;
        }
        bool cut = style != shownMode || follow != shownFollow;
        if (cut) tvNode = -1;
        shownMode = style; shownFollow = follow;
        Vector3 position; Vector3 look = focus; float fov = 60;
        switch (style)
        {
            case 1: // trackside camera, zooms like a TV broadcast
                position = TvCamera(target.position);
                float distance = Vector3.Distance(position, focus);
                fov = Mathf.Clamp(2 * Mathf.Atan(7f / Mathf.Max(1, distance)) * Mathf.Rad2Deg, 9, 55);
                break;
            case 2: position = Unblocked(focus, target.position + heading * new Vector3(0, 3.5f, -9)); look = focus + heading * Vector3.forward * 2; fov = 65; break;
            case 3: position = target.position + heading * new Vector3(0, 16, -18); look = focus + heading * Vector3.forward * 4; fov = 55; break;
            case 4:
                float a = replayTime * .25f;
                position = Unblocked(focus, target.position + new Vector3(Mathf.Sin(a) * 24, 14, Mathf.Cos(a) * 24)); fov = 50; break;
            default: // whole map
                MapView(out position, out look, out fov); break;
        }
        float blend = cut || style == 1 ? 1 : 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime);
        view.transform.position = Vector3.Lerp(view.transform.position, position, blend);
        var wanted = Quaternion.LookRotation(look - view.transform.position, Vector3.up);
        view.transform.rotation = cut ? wanted : Quaternion.Slerp(view.transform.rotation, wanted, 1 - Mathf.Exp(-10 * Time.unscaledDeltaTime));
        view.fieldOfView = cut ? fov : Mathf.Lerp(view.fieldOfView, fov, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime));
    }

    Vector3 TvCamera(Vector3 kart)
    {
        if (route == null || route.Length < 3) return kart + Vector3.up * 12 + Vector3.back * 25;
        int nearest = 0; float best = float.MaxValue;
        for (int i = 0; i < route.Length; i++) { float d = (route[i] - kart).sqrMagnitude; if (d < best) { best = d; nearest = i; } }
        int next = (nearest + 1) % route.Length;
        Vector3 focus = kart + Vector3.up * 1.5f;
        // the kart has passed the camera's node (or none chosen yet): place the next camera ahead
        bool passed = tvNode >= 0 && Vector3.Dot(kart - route[tvNode], route[(tvNode + 1) % route.Length] - route[tvNode]) > 0
                      && (route[tvNode] - kart).sqrMagnitude > 18 * 18;
        // something (a wall, a tree, an item box) hides the kart for a moment: change camera
        tvHidden = Clear(tvPos, focus) ? 0 : tvHidden + Time.unscaledDeltaTime;
        if (tvNode < 0 || passed || (route[tvNode] - kart).sqrMagnitude > 160 * 160 || tvHidden > .35f && Time.unscaledTime - tvCut > 1)
        {
            if (tvHidden > .35f && tvNode >= 0 && !passed) tvNode = (tvNode + 1) % route.Length; else tvNode = next;
            tvPos = Tripod(tvNode, focus);
            tvHidden = 0; tvCut = Time.unscaledTime;
        }
        return tvPos;
    }
    float tvHidden, tvCut;
    Vector3[] boxes;

    Vector3 Tripod(int node, Vector3 focus)
    {
        Vector3 here = route[node], along = route[(node + 1) % route.Length] - route[(node + route.Length - 1) % route.Length];
        Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
        Vector3 fallback = here + Vector3.up * 14;
        foreach (var candidate in new[] { here + side * 16, here - side * 16, here + side * 10 - along.normalized * 10, here - side * 10 - along.normalized * 10, here + side * 22, here - side * 22 })
        {
            Vector3 p = candidate;
            if (Physics.Raycast(p + Vector3.up * 40, Vector3.down, out var hit, 80, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + 5;
            else p.y = here.y + 5;
            if (Clear(p, here + Vector3.up * 1.5f) && Clear(p, focus)) return p;
        }
        return fallback;
    }

    // Line of sight: no solid object and no item box (a trigger, so ignored by the raycast) in between.
    bool Clear(Vector3 from, Vector3 to)
    {
        Vector3 ray = to - from; float length = ray.magnitude;
        if (length < .01f) return true;
        if (Physics.Raycast(from, ray / length, length - 1.5f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (boxes == null)
        {
            var found = GameObject.FindGameObjectsWithTag("ItemBox");
            boxes = new Vector3[found.Length];
            for (int i = 0; i < found.Length; i++) boxes[i] = found[i].transform.position;
        }
        foreach (var box in boxes)
        {
            float k = Mathf.Clamp01(Vector3.Dot(box - from, ray) / (length * length));
            if (k > .02f && k < .95f && (from + ray * k - box).sqrMagnitude < 4.5f * 4.5f) return false;
        }
        return true;
    }

    void MapView(out Vector3 position, out Vector3 look, out float fov)
    {
        fov = 50;
        if (route == null || route.Length == 0) { look = Vector3.zero; position = Vector3.up * 500; return; }
        var bounds = new Bounds(route[0], Vector3.zero);
        foreach (var p in route) bounds.Encapsulate(p);
        float extent = Mathf.Max(bounds.extents.x, bounds.extents.z);
        look = bounds.center;
        position = bounds.center + new Vector3(0, extent * 2.7f, -extent * .75f);
    }

    Vector3 Unblocked(Vector3 focus, Vector3 desired)
    {
        Vector3 ray = desired - focus; float distance = ray.magnitude;
        foreach (var hit in Physics.RaycastAll(focus, ray.normalized, distance, ~0, QueryTriggerInteraction.Ignore))
            distance = Mathf.Min(distance, Mathf.Max(3, hit.distance - .3f));
        return focus + ray.normalized * distance;
    }

    // ---------------------------------------------------------------- helpers
    static int Seek(List<float> time, float at, ref int cursor)
    {
        int n = time.Count;
        if (n == 0 || at < time[0]) return -1;
        cursor = Mathf.Clamp(cursor, 0, n - 1);
        if (time[cursor] <= at && (cursor == n - 1 || time[cursor + 1] > at)) return cursor;
        if (cursor + 1 < n - 1 && time[cursor + 1] <= at && time[cursor + 2] > at) return ++cursor;
        int lo = 0, hi = n - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (time[mid] <= at) lo = mid; else hi = mid - 1; }
        return cursor = lo;
    }

    static bool Pressed(KeyCode key, System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> button)
    {
        if (Time.timeScale == 0) return false; // pause menu open
        var pad = Gamepad.current;
        return Input.GetKeyDown(key) || pad != null && button(pad).wasPressedThisFrame;
    }

    int SampleIndex(float at)
    {
        int cursor = 0, i = Seek(samples, at, ref cursor);
        return Mathf.Clamp(i, 0, samples.Count - 1);
    }

    // ---------------------------------------------------------------- interface
    void Styles()
    {
        if (small != null) return;
        white = Texture2D.whiteTexture;
        small = new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Color.white } };
        bold = new GUIStyle(small) { fontStyle = FontStyle.Bold, fontSize = 19 };
        big = new GUIStyle(bold) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
    }
    void Fill(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old; }

    void OnGUI()
    {
        Styles();
        if (!Playing)
        {
            if (RACE_MANAGER.RACE_COMPLETED && samples.Count > 0 && Time.timeScale > 0)
            {
                var r = new Rect(Screen.width / 2 - 230, Screen.height - 70, 460, 46);
                Fill(r, new Color(0, 0, 0, .6f));
                GUI.Label(r, "R  /  △ Y : revoir la course", big);
            }
            return;
        }
        if (samples.Count == 0 || hideInfo) return; // H: clean picture for filming
        int s = SampleIndex(replayTime);
        float start = Mathf.Max(0, raceStart), end = samples[samples.Count - 1];
        float shown = Mathf.Max(0, replayTime - start);

        // top bar
        Fill(new Rect(0, 0, Screen.width, 44), new Color(0, 0, 0, .55f));
        Fill(new Rect(16, 14, 16, 16), (Time.unscaledTime % 1) < .6f ? new Color(1, .2f, .25f) : new Color(.5f, .1f, .12f));
        GUI.Label(new Rect(40, 10, 220, 28), "REPLAY", bold);
        var me = racers[follow];
        GUI.Label(new Rect(150, 11, Screen.width - 300, 28),
            $"{(int)(shown / 60)}:{shown % 60:00.0}   |   Caméra : {ModeNames[mode]}   |   Suivi : {me.label} (tour {Mathf.Min(3, Mathf.Max(1, me.lap[s]))}/3)   |   Vitesse x{speed:0.##}{(paused ? "   |   PAUSE" : "")}", small);

        // names above the karts
        foreach (var r in racers)
        {
            if (!r.root) continue;
            Vector3 p = view.WorldToScreenPoint(r.root.transform.position + Vector3.up * 3f);
            if (p.z <= 0) continue;
            bool map = (mode == 0 ? autoStyle : mode) == 5;
            if (!map && r != me && p.z > 120) continue;
            var label = map ? $"{Rank(r, s)}. {r.label}" : r.label;
            var st = new GUIStyle(r == me ? bold : small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = r.color } };
            var rect = new Rect(p.x - 90, Screen.height - p.y - 26, 180, 24);
            Fill(new Rect(rect.center.x - st.CalcSize(new GUIContent(label)).x / 2 - 6, rect.y, st.CalcSize(new GUIContent(label)).x + 12, 24), new Color(0, 0, 0, .45f));
            GUI.Label(rect, label, st);
            if (map) Fill(new Rect(p.x - 5, Screen.height - p.y + 20, 10, 10), r.color);
        }

        // standings at this moment of the race
        var order = new List<Racer>(racers);
        order.Sort((a, b) => Rank(a, s).CompareTo(Rank(b, s)));
        Fill(new Rect(14, 58, 230, 18 + order.Count * 28), new Color(0, 0, 0, .55f));
        for (int i = 0; i < order.Count; i++)
        {
            var r = order[i];
            var row = new Rect(24, 66 + i * 28, 210, 26);
            if (r == me) Fill(new Rect(16, row.y - 1, 226, 27), new Color(1, 1, 1, .15f));
            var st = new GUIStyle(r == me ? bold : small) { normal = { textColor = r.color } };
            GUI.Label(row, $"{i + 1}.  {r.label}", st);
        }

        // timeline and controls
        float k = Mathf.InverseLerp(Mathf.Max(0, start - 1), end, replayTime);
        Fill(new Rect(0, Screen.height - 58, Screen.width, 58), new Color(0, 0, 0, .55f));
        Fill(new Rect(20, Screen.height - 50, Screen.width - 40, 6), new Color(1, 1, 1, .25f));
        Fill(new Rect(20, Screen.height - 50, (Screen.width - 40) * k, 6), new Color(1, .25f, .3f));
        GUI.Label(new Rect(20, Screen.height - 38, Screen.width - 40, 30),
            "C / R1 : caméra   ←→ : kart suivi   ↑↓ : vitesse   Espace / □ : pause   R / △ : recommencer   H : masquer les infos   Retour / ○ : quitter", small);
    }

    int Rank(Racer r, int sample)
    {
        int p = sample < r.position.Count ? r.position[sample] : 0;
        return p > 0 ? p : 99;
    }
}
