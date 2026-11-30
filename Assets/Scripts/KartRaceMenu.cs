using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Runtime UI shared by normal races; does not alter autonomous controls.
[DefaultExecutionOrder(-1000)]
public sealed class KartRaceMenu : MonoBehaviour
{
    public enum Page { Closed, Menu, Controls, Restart }
    public Page CurrentPage { get; private set; }
    float resumeScale = 1;
    bool resumeAudio;
    int selected;
    float nextNavigation;
    Texture2D disc, controller;
    GUIStyle title, heading, body, small, centered;
    static readonly Color Ink = new Color(.045f,.065f,.105f);
    static readonly Color Card = new Color(.085f,.115f,.17f);
    static readonly Color Muted = new Color(.66f,.73f,.83f);
    static readonly Color Accent = new Color(.35f,.8f,1);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if ((scene.name == "MooMooMeadows" || scene.name == "MarioCircuit") && !MooMooRival.LearningSession
            && KartRunSettings.Argument("kart-spectator", "0") != "1")
            new GameObject("Race options and controller guide").AddComponent<KartRaceMenu>();
    }
    void Update()
    {
        var pad = Gamepad.current;
        bool options = (pad != null && pad.startButton.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Escape);
        if (options) { if (CurrentPage == Page.Closed) Open(); else Close(); return; }
        if (CurrentPage == Page.Closed) return;
        if ((pad != null && pad.buttonEast.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Backspace))
        { Back(); return; }
        float axis = pad == null ? 0 : pad.dpad.y.ReadValue() + pad.leftStick.y.ReadValue();
        int move = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
        if (Mathf.Abs(axis) > .5f && Time.unscaledTime >= nextNavigation)
        { move = axis > 0 ? -1 : 1; nextNavigation = Time.unscaledTime + .22f; }
        if (Mathf.Abs(axis) < .2f) nextNavigation = 0;
        if (move != 0) selected = (selected + move + 2) % 2;
        if ((pad != null && pad.buttonSouth.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Return))
        {
            if (CurrentPage == Page.Menu) Show(selected == 0 ? Page.Controls : Page.Restart);
            else if (CurrentPage == Page.Restart) { if (selected == 1) RestartRace(); else Back(); }
        }
    }
    public void Open()
    {
        if (CurrentPage != Page.Closed) return;
        resumeScale = Time.timeScale; resumeAudio = AudioListener.pause;
        Time.timeScale = 0; AudioListener.pause = true; KartGamepad.Blocked = true;
        Show(Page.Menu);
    }
    public void Show(Page page) { CurrentPage = page; selected = 0; }
    public void Close()
    {
        if (CurrentPage == Page.Closed) return;
        Time.timeScale = resumeScale; AudioListener.pause = resumeAudio;
        KartGamepad.Blocked = false; CurrentPage = Page.Closed;
    }
    public void Back() { if (CurrentPage == Page.Menu) Close(); else Show(Page.Menu); }
    public void RestartRace()
    {
        string scene = SceneManager.GetActiveScene().name;
        Close(); Time.timeScale = 1; AudioListener.pause = false;
        RACE_MANAGER.RACE_STARTED = RACE_MANAGER.RACE_COMPLETED = RACE_MANAGER.raceFinishStuff = false;
        RACE_MANAGER.countDownTime = 0;
        SceneManager.LoadScene(scene);
    }
    void OnDestroy() { Close(); if (disc) Destroy(disc); }
    void Styles()
    {
        if (title != null) return;
        title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
        title.normal.textColor = Color.white;
        heading = new GUIStyle(title) { fontSize = 22 };
        body = new GUIStyle(title) { fontSize = 19, fontStyle = FontStyle.Normal, wordWrap = true };
        small = new GUIStyle(body) { fontSize = 16 }; small.normal.textColor = Muted;
        centered = new GUIStyle(heading) { alignment = TextAnchor.MiddleCenter };
        disc = new Texture2D(64,64,TextureFormat.RGBA32,false);
        for (int y=0;y<64;y++) for(int x=0;x<64;x++)
        { float a=Mathf.Clamp01(32-Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(32,32))); disc.SetPixel(x,y,new Color(1,1,1,a)); }
        disc.Apply();
    }
    void Fill(Rect r, Color c) { var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old; }
    void Circle(float x,float y,float radius,Color c) { var old=GUI.color;GUI.color=c;GUI.DrawTexture(new Rect(x-radius,y-radius,radius*2,radius*2),disc);GUI.color=old; }
    void Round(Rect r, Color c, float radius=14)
    {
        Fill(new Rect(r.x+radius,r.y,r.width-2*radius,r.height),c);
        Fill(new Rect(r.x,r.y+radius,r.width,r.height-2*radius),c);
        Circle(r.x+radius,r.y+radius,radius,c);Circle(r.xMax-radius,r.y+radius,radius,c);
        Circle(r.x+radius,r.yMax-radius,radius,c);Circle(r.xMax-radius,r.yMax-radius,radius,c);
    }
    void Line(Vector2 a, Vector2 b, Color c, float width=2)
    {
        var matrix=GUI.matrix; Vector2 delta=b-a;
        GUI.matrix = matrix * Matrix4x4.Translate(a) * Matrix4x4.Rotate(Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg)) * Matrix4x4.Translate(-a);
        Fill(new Rect(a.x,a.y-width/2,delta.magnitude,width),c);GUI.matrix=matrix;
    }
    void Text(Rect r,string value,GUIStyle style) { GUI.Label(r,value,style); }
    bool Button(Rect r,string name,int index)
    {
        bool focused=selected==index || r.Contains(Event.current.mousePosition);
        Round(r,focused?new Color(.12f,.26f,.36f):Card);
        if(focused)Fill(new Rect(r.x,r.y+14,4,r.height-28),Accent);
        Text(new Rect(r.x+24,r.y+20,r.width-48,r.height-20),name,heading);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    void OptionsIcon(float x,float y,float scale=1)
    {
        Round(new Rect(x,y,32*scale,38*scale),new Color(.22f,.28f,.36f),10*scale);
        for(int i=0;i<3;i++)Fill(new Rect(x+9*scale,y+(11+6*i)*scale,14*scale,2*scale),Color.white);
    }
    void OnGUI()
    {
        Styles(); GUI.depth=-1000;
        var previous=GUI.matrix;
        float scale=Mathf.Min(Screen.width/1600f,Screen.height/900f);
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1600*scale)/2,(Screen.height-900*scale)/2,0),Quaternion.identity,Vector3.one*scale);
        if(CurrentPage==Page.Closed)
        {
            var r=new Rect(1360,24,212,60);Round(r,Ink);
            for(int i=0;i<3;i++)Fill(new Rect(1380,40+i*9,27,3),Color.white);
            OptionsIcon(1422,35,.95f);Text(new Rect(1464,41,100,30),"OPTIONS",small);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none))Open();
            GUI.matrix=previous;return;
        }
        Fill(new Rect(-1600,-900,4800,2700),new Color(0,0,0,.78f));
        if(CurrentPage==Page.Controls) DrawControls();
        else
        {
            Round(new Rect(470,205,660,490),Ink,24);
            OptionsIcon(510,242);Text(new Rect(565,240,510,55),CurrentPage==Page.Restart?"RECOMMENCER ?":"COURSE EN PAUSE",title);
            if(CurrentPage==Page.Menu)
            {
                Text(new Rect(510,309,580,45),"Reprends la route quand tu es prêt.",small);
                if(Button(new Rect(510,365,580,82),"Paramètres de la manette",0))Show(Page.Controls);
                if(Button(new Rect(510,465,580,82),"Recommencer la course",1))Show(Page.Restart);
            }
            else
            {
                Text(new Rect(510,315,580,70),"La course repartira du départ, avec tous les pilotes. La progression actuelle sera perdue.",body);
                if(Button(new Rect(510,410,580,75),"Annuler",0))Back();
                if(Button(new Rect(510,505,580,75),"Recommencer",1))RestartRace();
            }
            if(GUI.Button(new Rect(510,622,580,42),CurrentPage==Page.Menu?"Reprendre  •  Options / Échap":"Retour  •  Rond",small))Back();
        }
        GUI.matrix=previous;
    }
    void Callout(string label,string detail,Vector2 source,Vector2 elbow,Rect box)
    {
        Line(source,elbow,Accent);var end=new Vector2(box.x<800?box.xMax:box.x,elbow.y);
        Line(elbow,end,Accent);Circle(source.x,source.y,4,Accent);
        Text(box,label,heading);Text(new Rect(box.x,box.y+32,box.width,60),detail,small);
    }
    void DrawControls()
    {
        var panel = new Color(.085f,.095f,.115f,.97f);
        Round(new Rect(100,60,1400,785),new Color(.35f,.43f,.5f),26);
        Round(new Rect(101,61,1398,783),panel,25);
        Round(new Rect(148,100,8,44),Accent,4);
        Text(new Rect(182,95,970,55),"PARAMÈTRES DE LA MANETTE",title);
        Text(new Rect(184,155,900,32),"DUALSENSE / PS5  •  Commandes de course",body);
        bool connected=KartGamepad.Connected;
        Round(new Rect(1155,110,300,48),new Color(.25f,.49f,.62f),24);
        Round(new Rect(1156,111,298,46),new Color(.13f,.17f,.21f),23);
        Circle(1183,134,13,connected?Accent:Muted);
        if(connected) { Line(new Vector2(1177,134),new Vector2(1181,138),Ink,2);Line(new Vector2(1181,138),new Vector2(1190,129),Ink,2); }
        Text(new Rect(1208,120,240,35),connected?"Manette connectée":"Manette déconnectée",body);
        Fill(new Rect(145,200,1310,1),new Color(.3f,.33f,.37f,.6f));
        if(!controller) controller=Resources.Load<Texture2D>("DualSenseGuide");
        if(controller) GUI.DrawTexture(new Rect(565,300,480,320),controller,ScaleMode.ScaleToFit,true);
        Callout("L2  •  Freiner / reculer","Freine, puis recule en maintenant L2.",new Vector2(653,318),new Vector2(605,270),new Rect(155,231,345,85));
        Callout("L1  •  Objet derrière","Lance l’objet derrière le kart.",new Vector2(642,337),new Vector2(586,375),new Rect(155,336,345,85));
        Callout("STICK GAUCHE  •  Direction","Incline le stick pour doser les virages.",new Vector2(724,471),new Vector2(680,510),new Rect(155,471,360,85));
        Callout("R2  •  Accélérer","Dose la gâchette pour accélérer.",new Vector2(946,318),new Vector2(1002,260),new Rect(1090,221,360,85));
        Callout("R1  •  Objet devant","Utilise l’objet. Un champignon donne un boost.",new Vector2(958,337),new Vector2(1017,365),new Rect(1090,326,360,85));
        Callout("TRIANGLE  •  Retour sur piste","Replace ton kart si tu es bloqué.",new Vector2(949,368),new Vector2(1050,465),new Rect(1090,426,360,85));
        Callout("CROIX  •  Dérapage / figure","Maintiens avec une direction en roulant. Relâche pour le mini-turbo chargé.",new Vector2(949,439),new Vector2(1025,570),new Rect(1090,531,360,105));
        Fill(new Rect(155,678,365,1),Muted);Fill(new Rect(1080,678,365,1),Muted);
        Text(new Rect(535,653,530,50),"OPTIONS  •  pause / reprendre",centered);
        Text(new Rect(155,716,1280,30),"Croix sur un saut compatible : figure.  •  Les plaques orange donnent leur boost automatiquement.",small);
        Fill(new Rect(145,758,1310,1),new Color(.3f,.33f,.37f,.8f));
        Circle(173,800,18,new Color(.25f,.29f,.34f));Circle(173,800,16,panel);
        Circle(173,800,10,new Color(1,.38f,.4f));Circle(173,800,7,panel);
        if(GUI.Button(new Rect(205,782,420,40),"Retour  •  Rond / Retour arrière",body))Back();
        Fill(new Rect(630,784,1,32),new Color(.3f,.33f,.37f));
        OptionsIcon(672,782,.85f);
        if(GUI.Button(new Rect(720,782,620,40),"Reprendre  •  Options / Échap",body))Close();
    }
}