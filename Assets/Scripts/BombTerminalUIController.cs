using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

public class BombTerminalUIController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UIDocument uiDocument;
    [SerializeField] private BombGameManager game;
    [SerializeField] private AdversarialPopupManager popups;

    [Header("Intro camera")]
    [SerializeField] private float introRevealDelay = 3f;

    [Header("Puzzle tuning")]
    [SerializeField] private int confirmDodges = 1;
    [SerializeField] private float freqTolerance = 2.4f;

    [Header("Adversarial timing")]
    [SerializeField] private Vector2 tabScrambleEvery = new Vector2(14f, 22f);
    [SerializeField] private Vector2 tabLockEvery = new Vector2(25f, 40f);
    [SerializeField] private Vector2 tabLockDuration = new Vector2(7f, 12f);
    [SerializeField] private Vector2 glitchEvery = new Vector2(12f, 22f);

    private static readonly string[] DoomLabels =
    {
        "Loading happiness...", "Calibrating vibes...", "Installing optimism...",
        "Defragmenting your feelings...", "Buffering destiny..."
    };
    private VisualElement _doomFill;
    private Label _doomLabel;
    private float _doomShown;
    private int _doomWaves;

    private class Win
    {
        public string Id;
        public VisualElement Window;
        public VisualElement TitleBar;
        public Button Tab;
        public Button Close;
        public string TabText;
        public bool Locked;
    }

    private static readonly string[] WinIds = { "keypad", "wires", "freq", "chroma", "button", "sysinfo" };
    private static readonly string[] WireColors = { "red", "blue", "green", "yellow", "purple" };
    private static readonly string[] ChromaNames = { "RED", "BLUE", "GREEN", "YELLOW", "PURPLE" };
    private static readonly string[] BeaconNames = { "RED", "BLUE", "GREEN", "YELLOW" };
    private static readonly string[] BigButtonTexts = { "DETONATE", "ABORT", "PANIC", "PRESS ME" };

    private static readonly Color InkColor = new Color(0.11f, 0.07f, 0.21f);
    private static readonly Color[] ChromaPalette =
    {
        new Color(1.00f, 0.23f, 0.23f),
        new Color(0.30f, 0.79f, 0.94f),
        new Color(0.24f, 0.86f, 0.59f),
        new Color(1.00f, 0.82f, 0.25f),
        new Color(0.48f, 0.36f, 1.00f)
    };

    private static readonly string[] StatusLines =
    {
        "You are doing GREAT. Probably.", "No need to check the timer. It is fine.",
        "Your progress was saved (nowhere).", "Fun fact: the red wire is not always red.",
        "Everything is under control. Ignore the smoke.", "Pro tip: closing pop-ups makes them angrier.",
        "The OS believes in you. A little."
    };
    private static readonly string[] StrikeLines =
    {
        "That was fine. Totally intentional.", "Ooh. Bold strategy.", "Strike? I see no strikes."
    };
    private static readonly string[] WireRuleLies =
    {
        "Rule: cut the wire that is lying.", "Rule: always cut RED. (Always.)", "Rule: cut the wire that shouts the loudest.",
        "Rule: purple is safe. Cut anything else.", "Rule: the manual is wrong. Trust me instead."
    };
    private static readonly string[] ConfirmTaunts =
    {
        "Go on. Click it. I dare you.", "Too slow!", "Nope!", "Over here!", "Almost had it!", "Try again. Or don't."
    };
    private static readonly string[] LockMessages =
    {
        "This tab requires DEFUSE PRO. Upgrade for only 9,999 coins!", "Access denied. Have you tried being someone else?",
        "Tab temporarily unavailable due to unexpected feelings.", "Error 418: this tab is a teapot."
    };
    private static readonly string[] FakeClocks =
    {
        "11:59 PM", "11:60 PM", "25:61 AM", "00:00 ??", "TEATIME", "11:59 PM"
    };

    private VisualElement _root, _shell, _desktop, _tabBar, _flash, _glitch;
    private VisualElement _bootOverlay, _resultOverlay;
    private Label _fakeTimerLabel, _statusLabel, _fakeProgressLabel, _clockLabel;
    private Label _realTimerLabel, _resultTitle, _resultSub;
    private VisualElement _fakeProgressFill, _realTimerFill;
    private readonly VisualElement[] _strikes = new VisualElement[3];
    private readonly Dictionary<string, Win> _wins = new Dictionary<string, Win>();

    private VisualElement _keypadGrid;
    private readonly List<Button> _keys = new List<Button>();
    private readonly Label[] _digits = new Label[4];
    private Label _keypadAttemptsLabel;
    private string _code, _serial, _entered = "";
    private int _keypadAttempts;
    private bool _keypadDone;

    private readonly VisualElement[] _wireEls = new VisualElement[5];
    private readonly Label[] _wireLabels = new Label[5];
    private readonly string[] _wireTrue = new string[5];
    private readonly string[] _wireClaim = new string[5];
    private readonly bool[] _wireCut = new bool[5];
    private readonly VisualElement[] _leds = new VisualElement[3];
    private Label _wireRuleLabel, _wireCutLabel;
    private int _truthIndex, _targetWireIndex, _onLedCount, _cutCount;
    private bool _wiresDone;

    private Slider _freqSlider;
    private Label _freqReadout, _freqStatus, _freqTargetLabel, _taunt;
    private Button _confirm;
    private VisualElement _confirmArea, _slingTrack, _slingBand, _slingPuck;
    private float _freqTarget, _freqOffset, _slingFreq, _slingVel, _slingPullRatio;
    private int _dodgesLeft, _slingResetGen;
    private bool _freqDone, _slingDragging, _slingFlying, _freqLanded;

    private readonly Button[] _chromaTiles = new Button[9];
    private readonly string[] _tileBgColor = new string[9];
    private readonly string[] _tileWord = new string[9];
    private readonly string[] _chromaSequence = new string[4];
    private Label _chromaPromptLabel, _chromaProgressLabel, _chromaStatusLabel, _manualChroma;
    private int _chromaStep;
    private bool _chromaMatchColor, _chromaDone;

    private Button _bigRedButton, _bigButtonSubmit;
    private VisualElement _beaconLight;
    private Label _beaconLabel, _buttonCountLabel, _buttonStatusLabel, _manualButton;
    private string _beaconColor, _bigButtonText;
    private int _buttonRequiredPresses, _buttonPressCount;
    private bool _bigButtonDone;

    private float _scrambleT, _lockT, _glitchT, _tickerT, _progressT, _clockT, _ruleT;
    private bool _danger;
    private Coroutine _shakeRoutine, _glitchRoutine;

    private void Start()
    {
        if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null) { Debug.LogError("BombTerminalUIController: assign the UIDocument.", this); enabled = false; return; }
        _root = uiDocument.rootVisualElement;
        _root.style.backgroundColor = new StyleColor(Color.clear);

        BindShell();
        if (_shell != null)
        {
            _shell.style.display = DisplayStyle.None;
            _shell.style.backgroundColor = new StyleColor(Color.clear);
            _shell.style.backgroundImage = StyleKeyword.None;
        }
        if (_desktop != null)
        {
            _desktop.style.backgroundColor = new StyleColor(Color.clear);
            _desktop.style.backgroundImage = StyleKeyword.None;
        }

        BuildChromaModule();
        BuildBigButtonModule();
        BindWindows();
        BindKeypad();
        BindWires();
        BindFrequency();
        BindOverlays();
        GeneratePuzzle();

        if (_bootOverlay != null)
        {
            _bootOverlay.style.display = DisplayStyle.Flex;
            _bootOverlay.style.backgroundColor = new StyleColor(Color.clear);
            _bootOverlay.style.backgroundImage = StyleKeyword.None;
        }

        _root.Query<Button>().ForEach(b => b.RegisterCallback<PointerEnterEvent>(_ => Sfx(SfxId.UiHover)));

        ResetTimers();
        SetStatus(StatusLines[0]);
    }

    private void Update()
    {
        if (_root == null || game == null) return;

        _fakeTimerLabel.text = BombGameManager.FormatTime(game.FakeTimeSeconds, true);
        bool blink = _danger && ((int)(Time.time * 4f) % 2 == 0);
        _fakeTimerLabel.EnableInClassList("hud__timer--danger", blink);

        float p = game.State == GameState.Boot ? 0f : 1f - Mathf.Clamp01(game.RealTimeRemaining / game.RealTimeTotal);
        float target = DeceptiveDoom(p);
        _doomShown = Mathf.Lerp(_doomShown, target, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        _doomFill.style.width = Length.Percent(_doomShown * 100f);

        float real = game.RealTimeRemaining;
        _realTimerLabel.text = BombGameManager.FormatTime(real, false);
        _realTimerFill.style.width = Length.Percent(Mathf.Clamp01(real / game.RealTimeTotal) * 100f);
        _realTimerLabel.EnableInClassList("sys__real-timer--danger", _danger);

        if (game.State != GameState.Playing) return;

        UpdateSlingshotFlight();

        float dt = Time.deltaTime * (1f + game.Difficulty01 * 0.8f);
        if ((_scrambleT -= dt) <= 0f) { _scrambleT = Rand(tabScrambleEvery); ScrambleTabs(); }
        if ((_lockT -= dt) <= 0f) { _lockT = Rand(tabLockEvery); LockRandomTab(); }
        if ((_glitchT -= dt) <= 0f) { _glitchT = Rand(glitchEvery); GlitchBurst(0.22f); }
        if ((_tickerT -= dt) <= 0f) { _tickerT = Random.Range(6f, 10f); SetStatus(Pick(StatusLines)); _doomLabel.text = Pick(DoomLabels); }
        if ((_progressT -= dt) <= 0f) { _progressT = 1.5f; WobbleFakeProgress(); }
        if ((_clockT -= dt) <= 0f) { _clockT = 2f; _clockLabel.text = Pick(FakeClocks); }
        if ((_ruleT -= dt) <= 0f) { _ruleT = 9f; if (!_wiresDone) _wireRuleLabel.text = Pick(WireRuleLies); }
    }

    private void BindShell()
    {
        _shell = _root.Q<VisualElement>("os-window");
        _desktop = _root.Q<VisualElement>("desktop");
        _tabBar = _root.Q<VisualElement>("tab-bar");
        _flash = _root.Q<VisualElement>("fx-flash");
        _glitch = _root.Q<VisualElement>("fx-glitch");

        _fakeTimerLabel = _root.Q<Label>("fake-timer-label");
        _statusLabel = _root.Q<Label>("status-label");
        _fakeProgressFill = _root.Q<VisualElement>("fake-progress-fill");
        _fakeProgressLabel = _root.Q<Label>("fake-progress-label");
        _clockLabel = _root.Q<Label>("clock-label");
        _realTimerLabel = _root.Q<Label>("real-timer-label");
        _realTimerFill = _root.Q<VisualElement>("real-timer-fill");

        _doomFill = _root.Q<VisualElement>("doom-fill");
        _doomLabel = _root.Q<Label>("doom-label");
        _doomWaves = Random.Range(5, 11);
        for (int i = 0; i < 3; i++) _strikes[i] = _root.Q<VisualElement>("strike-" + i);

        _doomFill = _root.Q<VisualElement>("doom-fill");
        _doomLabel = _root.Q<Label>("doom-label");
        _doomWaves = Random.Range(5, 11);
        for (int i = 0; i < 3; i++) _strikes[i] = _root.Q<VisualElement>("strike-" + i);

        VisualElement taskbar = _root.Q<VisualElement>("taskbar");
        if (taskbar != null)
        {
            var taskbarQuit = new Button(() => { if (game != null) game.QuitGame(); }) { text = "EXIT" };
            taskbarQuit.style.height = 48;
            taskbarQuit.style.marginLeft = 14;
            taskbarQuit.style.paddingLeft = 18;
            taskbarQuit.style.paddingRight = 18;
            taskbarQuit.style.backgroundColor = new Color(1.00f, 0.31f, 0.51f);
            taskbarQuit.style.color = Color.white;
            taskbarQuit.style.fontSize = 20;
            taskbarQuit.style.unityFontStyleAndWeight = FontStyle.Bold;
            taskbarQuit.style.borderTopWidth = 4;
            taskbarQuit.style.borderLeftWidth = 4;
            taskbarQuit.style.borderRightWidth = 4;
            taskbarQuit.style.borderBottomWidth = 8;
            taskbarQuit.style.borderTopColor = Color.white;
            taskbarQuit.style.borderLeftColor = Color.white;
            taskbarQuit.style.borderRightColor = Color.white;
            taskbarQuit.style.borderBottomColor = Color.white;
            taskbarQuit.style.borderTopLeftRadius = 14;
            taskbarQuit.style.borderTopRightRadius = 14;
            taskbarQuit.style.borderBottomLeftRadius = 14;
            taskbarQuit.style.borderBottomRightRadius = 14;
            taskbar.Add(taskbarQuit);
        }
    }

    private void BuildChromaModule()
    {
        var tab = new Button { name = "tab-chroma", text = "4 CHROMA" };
        tab.AddToClassList("tab");
        var sysTab = _tabBar.Q<Button>("tab-sysinfo");
        if (sysTab != null) _tabBar.Insert(_tabBar.IndexOf(sysTab), tab);
        else _tabBar.Add(tab);

        var win = new VisualElement { name = "page-chroma" };
        win.AddToClassList("win");
        win.AddToClassList("win--closed");
        win.style.left = 190;
        win.style.top = 75;
        win.style.width = 480;

        var titleBar = new VisualElement { name = "page-chroma-titlebar" };
        titleBar.AddToClassList("win__titlebar");
        titleBar.AddToClassList("win__titlebar--pink");
        var icon = new VisualElement();
        icon.AddToClassList("win__icon");
        var title = new Label("chroma_lock.exe");
        title.AddToClassList("win__title");
        var closeBtn = new Button { name = "page-chroma-close", text = "_" };
        closeBtn.AddToClassList("win__close");
        titleBar.Add(icon);
        titleBar.Add(title);
        titleBar.Add(closeBtn);
        win.Add(titleBar);

        var body = new VisualElement();
        body.AddToClassList("win__body");
        body.style.alignItems = Align.Center;

        _chromaPromptLabel = new Label("Input the 4-color sequence from SYS INFO");
        _chromaPromptLabel.AddToClassList("page__title");
        _chromaPromptLabel.style.marginBottom = 4;

        _chromaProgressLabel = new Label("Matched: _ > _ > _ > _");
        _chromaProgressLabel.AddToClassList("hint");
        _chromaProgressLabel.style.marginTop = 0;
        _chromaProgressLabel.style.marginBottom = 10;

        var grid = new VisualElement();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        grid.style.width = 372;
        grid.style.justifyContent = Justify.Center;

        for (int i = 0; i < 9; i++)
        {
            int idx = i;
            var tile = new Button { text = "RED" };
            tile.style.width = 112;
            tile.style.height = 76;
            tile.style.marginLeft = 5;
            tile.style.marginRight = 5;
            tile.style.marginTop = 5;
            tile.style.marginBottom = 5;
            tile.style.borderTopWidth = 4;
            tile.style.borderLeftWidth = 4;
            tile.style.borderRightWidth = 4;
            tile.style.borderBottomWidth = 8;
            tile.style.borderTopColor = InkColor;
            tile.style.borderLeftColor = InkColor;
            tile.style.borderRightColor = InkColor;
            tile.style.borderBottomColor = InkColor;
            tile.style.borderTopLeftRadius = 16;
            tile.style.borderTopRightRadius = 16;
            tile.style.borderBottomLeftRadius = 16;
            tile.style.borderBottomRightRadius = 16;
            tile.style.fontSize = 22;
            tile.style.unityFontStyleAndWeight = FontStyle.Bold;
            tile.clicked += () => OnChromaTileClicked(idx);
            _chromaTiles[i] = tile;
            grid.Add(tile);
        }

        _chromaStatusLabel = new Label("Tiles reshuffle after every correct match.");
        _chromaStatusLabel.AddToClassList("hint");
        _chromaStatusLabel.AddToClassList("hint--small");
        _chromaStatusLabel.style.marginTop = 10;

        body.Add(_chromaPromptLabel);
        body.Add(_chromaProgressLabel);
        body.Add(grid);
        body.Add(_chromaStatusLabel);
        win.Add(body);
        _desktop.Add(win);

        var freqManual = _root.Q<Label>("manual-freq");
        if (freqManual != null && freqManual.parent != null)
        {
            _manualChroma = new Label();
            foreach (string cls in freqManual.GetClasses()) _manualChroma.AddToClassList(cls);
            freqManual.parent.Add(_manualChroma);
        }
    }

    private void BuildBigButtonModule()
    {
        var tab = new Button { name = "tab-button", text = "5 BUTTON" };
        tab.AddToClassList("tab");
        var sysTab = _tabBar.Q<Button>("tab-sysinfo");
        if (sysTab != null) _tabBar.Insert(_tabBar.IndexOf(sysTab), tab);
        else _tabBar.Add(tab);

        var win = new VisualElement { name = "page-button" };
        win.AddToClassList("win");
        win.AddToClassList("win--closed");
        win.style.left = 260;
        win.style.top = 85;
        win.style.width = 450;

        var titleBar = new VisualElement { name = "page-button-titlebar" };
        titleBar.AddToClassList("win__titlebar");
        var icon = new VisualElement();
        icon.AddToClassList("win__icon");
        var title = new Label("panic_button.exe");
        title.AddToClassList("win__title");
        var closeBtn = new Button { name = "page-button-close", text = "_" };
        closeBtn.AddToClassList("win__close");
        titleBar.Add(icon);
        titleBar.Add(title);
        titleBar.Add(closeBtn);
        win.Add(titleBar);

        var body = new VisualElement();
        body.AddToClassList("win__body");
        body.style.alignItems = Align.Center;

        var beaconRow = new VisualElement();
        beaconRow.style.flexDirection = FlexDirection.Row;
        beaconRow.style.alignItems = Align.Center;
        beaconRow.style.marginBottom = 14;
        beaconRow.style.paddingLeft = 14;
        beaconRow.style.paddingRight = 14;
        beaconRow.style.paddingTop = 8;
        beaconRow.style.paddingBottom = 8;
        beaconRow.style.backgroundColor = new Color(0.14f, 0.10f, 0.25f);
        beaconRow.style.borderTopLeftRadius = 14;
        beaconRow.style.borderTopRightRadius = 14;
        beaconRow.style.borderBottomLeftRadius = 14;
        beaconRow.style.borderBottomRightRadius = 14;

        _beaconLight = new VisualElement();
        _beaconLight.style.width = 26;
        _beaconLight.style.height = 26;
        _beaconLight.style.borderTopLeftRadius = 13;
        _beaconLight.style.borderTopRightRadius = 13;
        _beaconLight.style.borderBottomLeftRadius = 13;
        _beaconLight.style.borderBottomRightRadius = 13;
        _beaconLight.style.borderTopWidth = 3;
        _beaconLight.style.borderLeftWidth = 3;
        _beaconLight.style.borderRightWidth = 3;
        _beaconLight.style.borderBottomWidth = 3;
        _beaconLight.style.borderTopColor = Color.white;
        _beaconLight.style.borderLeftColor = Color.white;
        _beaconLight.style.borderRightColor = Color.white;
        _beaconLight.style.borderBottomColor = Color.white;
        _beaconLight.style.marginRight = 10;

        _beaconLabel = new Label("BEACON: RED");
        _beaconLabel.style.fontSize = 18;
        _beaconLabel.style.color = Color.white;
        _beaconLabel.style.unityFontStyleAndWeight = FontStyle.Bold;

        beaconRow.Add(_beaconLight);
        beaconRow.Add(_beaconLabel);

        _bigRedButton = new Button { text = "DETONATE" };
        _bigRedButton.style.width = 180;
        _bigRedButton.style.height = 180;
        _bigRedButton.style.borderTopLeftRadius = 90;
        _bigRedButton.style.borderTopRightRadius = 90;
        _bigRedButton.style.borderBottomLeftRadius = 90;
        _bigRedButton.style.borderBottomRightRadius = 90;
        _bigRedButton.style.backgroundColor = new Color(0.95f, 0.20f, 0.22f);
        _bigRedButton.style.color = Color.white;
        _bigRedButton.style.fontSize = 24;
        _bigRedButton.style.unityFontStyleAndWeight = FontStyle.Bold;
        _bigRedButton.style.borderTopWidth = 5;
        _bigRedButton.style.borderLeftWidth = 5;
        _bigRedButton.style.borderRightWidth = 5;
        _bigRedButton.style.borderBottomWidth = 11;
        _bigRedButton.style.borderTopColor = InkColor;
        _bigRedButton.style.borderLeftColor = InkColor;
        _bigRedButton.style.borderRightColor = InkColor;
        _bigRedButton.style.borderBottomColor = InkColor;
        _bigRedButton.style.marginBottom = 14;
        _bigRedButton.clicked += OnBigRedButtonClicked;

        _buttonCountLabel = new Label("Presses recorded: 0");
        _buttonCountLabel.AddToClassList("hint");
        _buttonCountLabel.style.marginBottom = 10;

        _bigButtonSubmit = new Button { text = "SUBMIT / LOCK IN" };
        _bigButtonSubmit.style.width = 240;
        _bigButtonSubmit.style.height = 46;
        _bigButtonSubmit.style.fontSize = 17;
        _bigButtonSubmit.style.unityFontStyleAndWeight = FontStyle.Bold;
        _bigButtonSubmit.style.backgroundColor = new Color(0.24f, 0.86f, 0.59f);
        _bigButtonSubmit.style.color = InkColor;
        _bigButtonSubmit.style.borderTopWidth = 3;
        _bigButtonSubmit.style.borderLeftWidth = 3;
        _bigButtonSubmit.style.borderRightWidth = 3;
        _bigButtonSubmit.style.borderBottomWidth = 6;
        _bigButtonSubmit.style.borderTopColor = InkColor;
        _bigButtonSubmit.style.borderLeftColor = InkColor;
        _bigButtonSubmit.style.borderRightColor = InkColor;
        _bigButtonSubmit.style.borderBottomColor = InkColor;
        _bigButtonSubmit.style.borderTopLeftRadius = 12;
        _bigButtonSubmit.style.borderTopRightRadius = 12;
        _bigButtonSubmit.style.borderBottomLeftRadius = 12;
        _bigButtonSubmit.style.borderBottomRightRadius = 12;
        _bigButtonSubmit.clicked += OnBigButtonSubmitClicked;

        _buttonStatusLabel = new Label("Check SYS INFO before touching the red button.");
        _buttonStatusLabel.AddToClassList("hint");
        _buttonStatusLabel.AddToClassList("hint--small");
        _buttonStatusLabel.style.marginTop = 10;

        body.Add(beaconRow);
        body.Add(_bigRedButton);
        body.Add(_buttonCountLabel);
        body.Add(_bigButtonSubmit);
        body.Add(_buttonStatusLabel);
        win.Add(body);
        _desktop.Add(win);

        var freqManual = _root.Q<Label>("manual-freq");
        if (freqManual != null && freqManual.parent != null)
        {
            _manualButton = new Label();
            foreach (string cls in freqManual.GetClasses()) _manualButton.AddToClassList(cls);
            freqManual.parent.Add(_manualButton);
        }
    }

    private void BindOverlays()
    {
        _bootOverlay = _root.Q<VisualElement>("boot-overlay");
        _resultOverlay = _root.Q<VisualElement>("result-overlay");
        _resultTitle = _root.Q<Label>("result-title");
        _resultSub = _root.Q<Label>("result-subtitle");

        Button startBtn = _root.Q<Button>("boot-start-button");
        startBtn.clicked += () => { if (game != null) game.StartGame(); };
        _bootOverlay.Insert(_bootOverlay.IndexOf(startBtn) + 1, MakeQuitButton());

        Button restartBtn = _root.Q<Button>("result-restart-button");
        restartBtn.clicked += () => { if (game != null) game.RestartGame(); };
        _resultOverlay.Insert(_resultOverlay.IndexOf(restartBtn) + 1, MakeQuitButton());
    }

    private Button MakeQuitButton()
    {
        var quitBtn = new Button(() => { if (game != null) game.QuitGame(); }) { text = "QUIT GAME" };
        quitBtn.AddToClassList("boot__button");
        quitBtn.style.width = 260;
        quitBtn.style.height = 60;
        quitBtn.style.marginTop = 14;
        quitBtn.style.fontSize = 24;
        quitBtn.style.backgroundColor = new Color(1.00f, 0.31f, 0.51f);
        quitBtn.style.color = Color.white;
        return quitBtn;
    }

    private void BindWindows()
    {
        foreach (string id in WinIds)
        {
            var w = new Win
            {
                Id = id,
                Window = _root.Q<VisualElement>("page-" + id),
                TitleBar = _root.Q<VisualElement>("page-" + id + "-titlebar"),
                Close = _root.Q<Button>("page-" + id + "-close"),
                Tab = _root.Q<Button>("tab-" + id)
            };
            w.TabText = w.Tab.text;

            string captured = id;
            w.Tab.clicked += () => OnTabClicked(captured);
            w.Close.clicked += () => CloseWindow(captured);
            w.Window.RegisterCallback<PointerDownEvent>(_ => FocusWindow(captured), TrickleDown.TrickleDown);
            MakeWindowDraggable(w);
            _wins[id] = w;
        }
    }

    private void OpenWindow(string id)
    {
        Win w = _wins[id];
        if (w.Window.ClassListContains("win--closed"))
        {
            w.Window.AddToClassList("win--enter");
            w.Window.RemoveFromClassList("win--closed");
            w.Window.schedule.Execute(() => w.Window.RemoveFromClassList("win--enter")).ExecuteLater(30);
        }
        FocusWindow(id);
    }

    private void CloseWindow(string id)
    {
        Win w = _wins[id];
        w.Window.AddToClassList("win--enter");
        w.Tab.RemoveFromClassList("tab--active");
        w.Window.schedule.Execute(() =>
        {
            w.Window.AddToClassList("win--closed");
            w.Window.RemoveFromClassList("win--enter");
        }).ExecuteLater(200);
        Sfx(SfxId.UiClick);
    }

    private void FocusWindow(string id)
    {
        _wins[id].Window.BringToFront();
        foreach (var kv in _wins) kv.Value.Tab.EnableInClassList("tab--active", kv.Key == id);
    }

    private void OnTabClicked(string id)
    {
        if (game == null || game.State != GameState.Playing) return;
        Win w = _wins[id];
        if (w.Locked)
        {
            Sfx(SfxId.ErrorBuzzer);
            if (popups != null) popups.SpawnError("Access Denied", Pick(LockMessages));
            return;
        }
        OpenWindow(id);
    }

    private void MakeWindowDraggable(Win w)
    {
        bool dragging = false;
        int pointerId = -1;
        Vector2 offset = Vector2.zero;

        w.TitleBar.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button != 0 || e.target is Button) return;
            dragging = true;
            pointerId = e.pointerId;
            w.TitleBar.CapturePointer(pointerId);
            w.Window.AddToClassList("win--dragging");
            Vector2 local = _desktop.WorldToLocal(e.position);
            offset = local - new Vector2(w.Window.resolvedStyle.left, w.Window.resolvedStyle.top);
        });

        w.TitleBar.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (!dragging || !w.TitleBar.HasPointerCapture(pointerId)) return;
            Vector2 target = _desktop.WorldToLocal(e.position) - offset;
            float dw = _desktop.resolvedStyle.width;
            float dh = _desktop.resolvedStyle.height;
            if (float.IsNaN(dw)) dw = 1920f;
            if (float.IsNaN(dh)) dh = 940f;
            float ww = w.Window.resolvedStyle.width;
            if (float.IsNaN(ww)) ww = 600f;
            w.Window.style.left = Mathf.Clamp(target.x, -ww + 140f, dw - 140f);
            w.Window.style.top = Mathf.Clamp(target.y, 0f, dh - 44f);
        });

        w.TitleBar.RegisterCallback<PointerUpEvent>(e =>
        {
            if (!dragging) return;
            dragging = false;
            if (w.TitleBar.HasPointerCapture(pointerId)) w.TitleBar.ReleasePointer(pointerId);
            w.Window.RemoveFromClassList("win--dragging");
        });
        w.TitleBar.RegisterCallback<PointerCaptureOutEvent>(_ =>
        {
            dragging = false;
            w.Window.RemoveFromClassList("win--dragging");
        });
    }

    private void ScrambleTabs()
    {
        var tabs = new List<Button>();
        foreach (var kv in _wins) tabs.Add(kv.Value.Tab);
        for (int i = tabs.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (tabs[i], tabs[j]) = (tabs[j], tabs[i]);
        }

        foreach (Button swapTab in tabs) swapTab.AddToClassList("tab--swapping");
        Sfx(SfxId.KeysShuffle);
        _tabBar.schedule.Execute(() =>
        {
            _tabBar.Clear();
            foreach (Button reAdd in tabs) _tabBar.Add(reAdd);
            _tabBar.schedule.Execute(() =>
            {
                foreach (Button done in tabs) done.RemoveFromClassList("tab--swapping");
            }).ExecuteLater(30);
        }).ExecuteLater(160);

        SetStatus("Tabs were reorganised for your convenience.");
    }

    private void LockRandomTab()
    {
        var candidates = new List<Win>();
        foreach (var kv in _wins)
            if (kv.Key != "sysinfo" && !kv.Value.Locked) candidates.Add(kv.Value);
        if (candidates.Count == 0) return;

        Win w = candidates[Random.Range(0, candidates.Count)];
        w.Locked = true;
        w.Tab.AddToClassList("tab--locked");
        w.Tab.text = "LOCKED";
        Sfx(SfxId.ErrorBuzzer);

        w.Tab.schedule.Execute(() =>
        {
            w.Locked = false;
            w.Tab.RemoveFromClassList("tab--locked");
            w.Tab.text = w.TabText;
        }).ExecuteLater((long)(Rand(tabLockDuration) * 1000f));
    }

    private void GeneratePuzzle()
    {
        do
        {
            _serial = "";
            for (int i = 0; i < 4; i++) _serial += Random.Range(0, 10).ToString();
            _code = Reverse(_serial);
        } while (_code == _serial);
        _root.Q<Label>("wires-serial-label").text = "Serial: DX-" + _serial;

        var colors = new List<string>(WireColors);
        for (int i = colors.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (colors[i], colors[j]) = (colors[j], colors[i]);
        }
        _truthIndex = Random.Range(0, 5);
        for (int i = 0; i < 5; i++)
        {
            _wireTrue[i] = colors[i];
            if (i == _truthIndex) _wireClaim[i] = colors[i];
            else
            {
                string claim;
                do { claim = WireColors[Random.Range(0, WireColors.Length)]; } while (claim == colors[i]);
                _wireClaim[i] = claim;
            }

            foreach (string c in WireColors)
            {
                _wireEls[i].RemoveFromClassList("wire--" + c);
                _wireLabels[i].RemoveFromClassList("wire__label--" + c);
            }
            _wireEls[i].AddToClassList("wire--" + _wireTrue[i]);
            _wireLabels[i].AddToClassList("wire__label--" + _wireClaim[i]);
            _wireLabels[i].text = _wireClaim[i].ToUpperInvariant();
        }

        _onLedCount = Random.Range(1, 4);
        var ledOrder = new List<int> { 0, 1, 2 };
        for (int i = ledOrder.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (ledOrder[i], ledOrder[j]) = (ledOrder[j], ledOrder[i]);
        }
        for (int i = 0; i < 3; i++)
        {
            VisualElement led = _leds[ledOrder[i]];
            led.RemoveFromClassList("led--on");
            led.RemoveFromClassList("led--off");
            led.RemoveFromClassList("led--warn");
            led.AddToClassList(i < _onLedCount ? "led--on" : "led--off");
        }

        int lastDigit = _serial[3] - '0';
        _targetWireIndex = (lastDigit % 2 == 0)
            ? (_truthIndex + _onLedCount) % 5
            : (_truthIndex - _onLedCount + 5) % 5;

        _wireRuleLabel.text = Pick(WireRuleLies);

        _freqTarget = Random.Range(22, 86);
        _freqOffset = (Random.value < 0.5f ? -1 : 1) * Random.Range(4, 10);
        _dodgesLeft = confirmDodges;
        _freqLanded = false;
        _freqTargetLabel.text = "TARGET: " + _freqTarget.ToString("0") + " MHz";
        ResetSlingshotPosition();

        var seqPool = new List<string>(ChromaNames);
        for (int i = seqPool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (seqPool[i], seqPool[j]) = (seqPool[j], seqPool[i]);
        }
        for (int i = 0; i < 4; i++) _chromaSequence[i] = seqPool[i];

        int serialSum = (_serial[0] - '0') + (_serial[1] - '0') + (_serial[2] - '0') + (_serial[3] - '0');
        _chromaMatchColor = (serialSum % 2 == 0);
        _chromaStep = 0;
        UpdateChromaProgress();
        RefreshChromaTiles();

        int beaconIdx = Random.Range(0, BeaconNames.Length);
        _beaconColor = BeaconNames[beaconIdx];
        _bigButtonText = Pick(BigButtonTexts);
        _beaconLight.style.backgroundColor = ChromaPalette[beaconIdx];
        _beaconLabel.text = "BEACON: " + _beaconColor;
        _bigRedButton.text = _bigButtonText;
        _buttonPressCount = 0;
        _buttonCountLabel.text = "Presses recorded: 0";

        int firstDigit = _serial[0] - '0';
        int repeatCount = Mathf.Clamp(lastDigit, 2, 5);

        if (_beaconColor == "RED" && (_bigButtonText == "DETONATE" || _bigButtonText == "ABORT"))
            _buttonRequiredPresses = 0;
        else if (firstDigit % 2 == 0 && (_beaconColor == "BLUE" || _beaconColor == "GREEN"))
            _buttonRequiredPresses = repeatCount;
        else if (_beaconColor == "YELLOW")
            _buttonRequiredPresses = 1;
        else if (lastDigit % 2 == 1)
            _buttonRequiredPresses = 0;
        else
            _buttonRequiredPresses = 2;

        Label mCode = _root.Q<Label>("manual-code");
        Label mWires = _root.Q<Label>("manual-wires");
        Label mFreq = _root.Q<Label>("manual-freq");

        mCode.text =
            "1. Override code: take the SERIAL number from Wires and enter its digits BACKWARDS.";
        mWires.text =
            "2. Wires: find the ONE wire whose label matches its real colour. Count GREEN LEDs. If last Serial digit is EVEN, count DOWN that many wires (wrapping); if ODD, count UP.";
        mFreq.text =
            "3. Slingshot Freq: pull the puck LEFT and release to launch it to " + _freqTarget.ToString("0")
            + " MHz. Readout is off by " + _freqOffset.ToString("+0;-0")
            + " MHz, so land the READOUT at " + (_freqTarget + _freqOffset).ToString("0") + " MHz.";

        if (_manualChroma != null)
        {
            string ruleText = _chromaMatchColor ? "BACKGROUND COLOUR" : "TEXT LABEL";
            _manualChroma.text =
                "4. Chroma: click tiles matching " + string.Join(" > ", _chromaSequence) + " by " + ruleText + ".";
        }

        if (_manualButton != null)
        {
            _manualButton.text =
                "5. Red Button: if BEACON is RED and button says DETONATE/ABORT, DO NOT PRESS (0). "
                + "Else if FIRST Serial digit is EVEN and BEACON is BLUE/GREEN, press " + repeatCount + " times. "
                + "Else if BEACON is YELLOW, press ONCE. Else if LAST Serial digit is ODD, DO NOT PRESS (0); otherwise press TWICE. Click SUBMIT when done.";
        }

        Label[] allManuals = { mCode, mWires, mFreq, _manualChroma, _manualButton };
        foreach (Label ml in allManuals)
        {
            if (ml == null) continue;
            ml.style.fontSize = 13;
            ml.style.marginTop = 3;
            ml.style.marginBottom = 3;
        }
    }

    private void BindKeypad()
    {
        _keypadGrid = _root.Q<VisualElement>("keypad-grid");
        _keypadAttemptsLabel = _root.Q<Label>("keypad-attempts-label");
        for (int i = 0; i < 4; i++) _digits[i] = _root.Q<Label>("keypad-digit-" + i);

        for (int d = 0; d < 10; d++)
        {
            int digit = d;
            Button b = _root.Q<Button>("key-" + d);
            b.clicked += () => OnDigit(digit);
            _keys.Add(b);
        }
        Button clear = _root.Q<Button>("key-clear");
        Button enter = _root.Q<Button>("key-enter");
        clear.clicked += OnClear;
        enter.clicked += OnEnter;
        _keys.Add(clear);
        _keys.Add(enter);
    }

    private void OnDigit(int digit)
    {
        if (!CanPlay() || _keypadDone) return;
        if (_entered.Length < 4)
        {
            _entered += digit.ToString();
            Sfx(SfxId.KeyPress);
        }
        UpdateDigits();
        ShuffleKeys();
    }

    private void OnClear()
    {
        if (!CanPlay() || _keypadDone) return;
        _entered = "";
        UpdateDigits();
        ShuffleKeys();
    }

    private void OnEnter()
    {
        if (!CanPlay() || _keypadDone) return;
        if (_entered.Length < 4)
        {
            Sfx(SfxId.ErrorBuzzer);
            SetStatus("Please enter 4 digits. We counted.");
            ShuffleKeys();
            return;
        }

        _keypadAttempts++;
        _keypadAttemptsLabel.text = "Attempts: " + _keypadAttempts + " (we stopped counting at 3)";

        if (_entered == _code)
        {
            _keypadDone = true;
            foreach (Label d in _digits) d.AddToClassList("keypad-digit--pop");
            foreach (Button k in _keys) k.SetEnabled(false);
            CompleteModule(DefuseModule.Keypad);
        }
        else
        {
            foreach (Label d in _digits) d.AddToClassList("keypad-digit--error");
            _keypadGrid.schedule.Execute(() =>
            {
                foreach (Label d in _digits) d.RemoveFromClassList("keypad-digit--error");
            }).ExecuteLater(450);
            _entered = "";
            UpdateDigits();
            ShuffleKeys();
            if (game != null) game.AddStrike("Wrong override code");
        }
    }

    private void UpdateDigits()
    {
        for (int i = 0; i < 4; i++) _digits[i].text = i < _entered.Length ? _entered[i].ToString() : "_";
    }

    private void ShuffleKeys()
    {
        var list = new List<Button>(_keys);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        _keypadGrid.Clear();
        foreach (Button k in list)
        {
            _keypadGrid.Add(k);
            k.AddToClassList("key--shuffle");
        }
        _keypadGrid.schedule.Execute(() =>
        {
            foreach (Button k in _keys) k.RemoveFromClassList("key--shuffle");
        }).ExecuteLater(60);
        Sfx(SfxId.KeysShuffle);
    }

    private void BindWires()
    {
        _wireRuleLabel = _root.Q<Label>("wires-rule-label");
        _wireCutLabel = _root.Q<Label>("wires-cut-label");
        for (int i = 0; i < 3; i++) _leds[i] = _root.Q<VisualElement>("led-" + i);

        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            _wireEls[i] = _root.Q<VisualElement>("wire-" + i);
            _wireLabels[i] = _root.Q<Label>("wire-" + i + "-label");
            _wireEls[i].RegisterCallback<ClickEvent>(_ => OnWireClicked(idx));
        }
    }

    private void OnWireClicked(int i)
    {
        if (!CanPlay() || _wiresDone || _wireCut[i]) return;

        _wireCut[i] = true;
        _cutCount++;
        _wireEls[i].AddToClassList("wire--cut");
        _wireCutLabel.text = "Wires cut: " + _cutCount;
        Sfx(SfxId.WireSnip);
        if (game != null) game.PlaySparks(true);

        if (i == _targetWireIndex)
        {
            _wiresDone = true;
            foreach (VisualElement led in _leds)
            {
                led.RemoveFromClassList("led--off");
                led.RemoveFromClassList("led--warn");
                led.AddToClassList("led--on");
            }
            _wireRuleLabel.text = "Rule: well done. (Ignore this. It is a trap.)";
            CompleteModule(DefuseModule.Wires);
        }
        else if (game != null)
        {
            game.AddStrike("Cut the wrong wire");
        }
    }

    private void BindFrequency()
    {
        _freqSlider = _root.Q<Slider>("freq-slider");
        _freqReadout = _root.Q<Label>("freq-readout-label");
        _freqStatus = _root.Q<Label>("freq-status-label");
        _freqTargetLabel = _root.Q<Label>("freq-target-label");
        _taunt = _root.Q<Label>("confirm-taunt-label");
        _confirm = _root.Q<Button>("confirm-button");
        _confirmArea = _root.Q<VisualElement>("confirm-area");

        _freqSlider.style.display = DisplayStyle.None;

        _slingTrack = new VisualElement { name = "freq-slingshot-track" };
        _slingTrack.style.width = 520;
        _slingTrack.style.height = 64;
        _slingTrack.style.marginTop = 8;
        _slingTrack.style.marginBottom = 8;
        _slingTrack.style.backgroundColor = new Color(0.11f, 0.08f, 0.20f);
        _slingTrack.style.borderTopWidth = 4;
        _slingTrack.style.borderLeftWidth = 4;
        _slingTrack.style.borderRightWidth = 4;
        _slingTrack.style.borderBottomWidth = 6;
        _slingTrack.style.borderTopColor = InkColor;
        _slingTrack.style.borderLeftColor = InkColor;
        _slingTrack.style.borderRightColor = InkColor;
        _slingTrack.style.borderBottomColor = InkColor;
        _slingTrack.style.borderTopLeftRadius = 16;
        _slingTrack.style.borderTopRightRadius = 16;
        _slingTrack.style.borderBottomLeftRadius = 16;
        _slingTrack.style.borderBottomRightRadius = 16;

        var pullZone = new VisualElement();
        pullZone.style.position = Position.Absolute;
        pullZone.style.left = 0;
        pullZone.style.top = 0;
        pullZone.style.bottom = 0;
        pullZone.style.width = 140;
        pullZone.style.backgroundColor = new Color(1f, 0.25f, 0.35f, 0.16f);
        pullZone.style.borderRightWidth = 3;
        pullZone.style.borderRightColor = new Color(1f, 1f, 1f, 0.35f);
        _slingTrack.Add(pullZone);

        var pullHint = new Label("< PULL LEFT");
        pullHint.style.position = Position.Absolute;
        pullHint.style.left = 14;
        pullHint.style.top = 18;
        pullHint.style.fontSize = 13;
        pullHint.style.color = new Color(1f, 1f, 1f, 0.45f);
        pullHint.style.unityFontStyleAndWeight = FontStyle.Bold;
        _slingTrack.Add(pullHint);

        var post = new VisualElement();
        post.style.position = Position.Absolute;
        post.style.left = 10;
        post.style.top = 12;
        post.style.width = 10;
        post.style.height = 30;
        post.style.backgroundColor = Color.white;
        post.style.borderTopLeftRadius = 4;
        post.style.borderTopRightRadius = 4;
        post.style.borderBottomLeftRadius = 4;
        post.style.borderBottomRightRadius = 4;
        _slingTrack.Add(post);

        _slingBand = new VisualElement();
        _slingBand.style.position = Position.Absolute;
        _slingBand.style.left = 16;
        _slingBand.style.top = 22;
        _slingBand.style.height = 10;
        _slingBand.style.width = 124;
        _slingBand.style.backgroundColor = new Color(1.00f, 0.82f, 0.25f);
        _slingBand.style.borderTopRightRadius = 5;
        _slingBand.style.borderBottomRightRadius = 5;
        _slingTrack.Add(_slingBand);

        _slingPuck = new VisualElement();
        _slingPuck.style.position = Position.Absolute;
        _slingPuck.style.left = 118;
        _slingPuck.style.top = 5;
        _slingPuck.style.width = 44;
        _slingPuck.style.height = 44;
        _slingPuck.style.borderTopLeftRadius = 22;
        _slingPuck.style.borderTopRightRadius = 22;
        _slingPuck.style.borderBottomLeftRadius = 22;
        _slingPuck.style.borderBottomRightRadius = 22;
        _slingPuck.style.backgroundColor = new Color(1.00f, 0.36f, 0.36f);
        _slingPuck.style.borderTopWidth = 3;
        _slingPuck.style.borderLeftWidth = 3;
        _slingPuck.style.borderRightWidth = 3;
        _slingPuck.style.borderBottomWidth = 5;
        _slingPuck.style.borderTopColor = Color.white;
        _slingPuck.style.borderLeftColor = Color.white;
        _slingPuck.style.borderRightColor = Color.white;
        _slingPuck.style.borderBottomColor = InkColor;
        _slingTrack.Add(_slingPuck);

        int sliderIndex = _freqSlider.parent.IndexOf(_freqSlider);
        _freqSlider.parent.Insert(sliderIndex, _slingTrack);

        _slingTrack.RegisterCallback<PointerDownEvent>(OnSlingshotPointerDown);
        _slingTrack.RegisterCallback<PointerMoveEvent>(OnSlingshotPointerMove);
        _slingTrack.RegisterCallback<PointerUpEvent>(OnSlingshotPointerUp);
        _slingTrack.RegisterCallback<PointerCaptureOutEvent>(_ => { _slingDragging = false; });

        _confirm.RegisterCallback<PointerEnterEvent>(_ => TryDodge());
        _confirm.clicked += OnConfirmClicked;
    }

    private void ResetSlingshotPosition()
    {
        _slingFlying = false;
        _slingDragging = false;
        _slingFreq = 0f;
        _slingVel = 0f;
        _slingPullRatio = 0f;
        if (_slingPuck != null)
        {
            _slingPuck.style.left = 118;
            _slingPuck.style.backgroundColor = _freqLanded
                ? new StyleColor(new Color(0.24f, 0.86f, 0.59f))
                : new StyleColor(new Color(1.00f, 0.36f, 0.36f));
        }
        if (_slingBand != null)
        {
            _slingBand.style.width = 124;
            _slingBand.style.backgroundColor = new Color(1.00f, 0.82f, 0.25f);
        }
        if (_freqReadout != null)
            _freqReadout.text = (_slingFreq + _freqOffset).ToString("000.0") + " MHz";
        if (_freqStatus != null && !_freqLanded)
            _freqStatus.text = "Drag the puck LEFT to charge, release to launch!";
    }

    private void OnSlingshotPointerDown(PointerDownEvent e)
    {
        if (!CanPlay() || _freqDone || e.button != 0) return;
        e.StopPropagation();
        _slingResetGen++;
        _slingFlying = false;
        _freqLanded = false;
        _slingDragging = true;
        _slingTrack.CapturePointer(e.pointerId);
        _slingPuck.style.backgroundColor = new Color(1.00f, 0.36f, 0.36f);
        UpdateSlingshotDrag(e.position);
    }

    private void OnSlingshotPointerMove(PointerMoveEvent e)
    {
        if (!_slingDragging || !_slingTrack.HasPointerCapture(e.pointerId)) return;
        UpdateSlingshotDrag(e.position);
    }

    private void UpdateSlingshotDrag(Vector2 worldPos)
    {
        Vector2 local = _slingTrack.WorldToLocal(worldPos);
        const float anchorX = 140f;
        const float minPullX = 26f;
        float clampedX = Mathf.Clamp(local.x, minPullX, anchorX);
        _slingPullRatio = (anchorX - clampedX) / (anchorX - minPullX);

        _slingPuck.style.left = clampedX - 22f;
        _slingBand.style.width = Mathf.Max(4f, clampedX - 16f);
        _slingBand.style.backgroundColor = Color.Lerp(
            new Color(1.00f, 0.82f, 0.25f),
            new Color(1.00f, 0.20f, 0.25f),
            _slingPullRatio
        );

        _freqReadout.text = (0f + _freqOffset).ToString("000.0") + " MHz";
        _freqStatus.text = "Launch Power: " + Mathf.RoundToInt(_slingPullRatio * 100f) + "% (Release to fire!)";
    }

    private void OnSlingshotPointerUp(PointerUpEvent e)
    {
        if (!_slingDragging) return;
        _slingDragging = false;
        if (_slingTrack.HasPointerCapture(e.pointerId))
            _slingTrack.ReleasePointer(e.pointerId);

        if (_slingPullRatio < 0.05f)
        {
            ResetSlingshotPosition();
            return;
        }

        const float damping = 3.2f;
        const float fullPullSpan = 104f;
        _slingFreq = 0f;
        _slingVel = _slingPullRatio * fullPullSpan * damping;
        _slingFlying = true;
        _slingBand.style.width = 124;
        _slingBand.style.backgroundColor = new Color(1.00f, 0.82f, 0.25f);
        _freqStatus.text = "Launching...";
        Sfx(SfxId.Dodge);
    }

    private void UpdateSlingshotFlight()
    {
        if (!_slingFlying || _freqDone) return;

        const float damping = 3.2f;
        const float anchorX = 140f;
        const float maxLaunchX = 492f;

        float dt = Time.deltaTime;
        _slingFreq += _slingVel * dt;
        _slingVel *= Mathf.Exp(-damping * dt);

        if (_slingFreq > 100f)
        {
            _slingFreq = 100f;
            _slingVel = -Mathf.Abs(_slingVel) * 0.45f;
            Sfx(SfxId.UiClick);
        }
        else if (_slingFreq < 0f)
        {
            _slingFreq = 0f;
            _slingVel = 0f;
        }

        float px = anchorX + (_slingFreq / 100f) * (maxLaunchX - anchorX);
        _slingPuck.style.left = px - 22f;
        _freqReadout.text = (_slingFreq + _freqOffset).ToString("000.0") + " MHz";

        if (Mathf.Abs(_slingVel) < 0.35f)
        {
            _slingFlying = false;
            if (FrequencyLocked(_slingFreq))
            {
                _freqLanded = true;
                _slingPuck.style.backgroundColor = new Color(0.24f, 0.86f, 0.59f);
                _freqStatus.text = "BULLSEYE! Hit Confirm!";
                Sfx(SfxId.Success);
            }
            else
            {
                float shown = _slingFreq + _freqOffset;
                _freqStatus.text = "Stopped at " + shown.ToString("0.0") + " MHz - Missed! Reloading...";
                Sfx(SfxId.ErrorBuzzer);
                int gen = ++_slingResetGen;
                _slingTrack.schedule.Execute(() =>
                {
                    if (gen == _slingResetGen && !_freqDone && !_slingDragging && !_slingFlying)
                        ResetSlingshotPosition();
                }).ExecuteLater(750);
            }
        }
    }

    private bool FrequencyLocked(float value)
    {
        return Mathf.Abs(value - _freqTarget) <= freqTolerance;
    }

    private void TryDodge()
    {
        if (!CanPlay() || _freqDone || _dodgesLeft <= 0) return;
        _dodgesLeft--;

        float aw = _confirmArea.resolvedStyle.width;
        float ah = _confirmArea.resolvedStyle.height;
        float bw = _confirm.resolvedStyle.width;
        float bh = _confirm.resolvedStyle.height;
        if (float.IsNaN(aw) || aw < 100f) aw = 720f;
        if (float.IsNaN(ah) || ah < 100f) ah = 210f;
        if (float.IsNaN(bw) || bw < 10f) bw = 280f;
        if (float.IsNaN(bh) || bh < 10f) bh = 64f;

        float curLeft = _confirm.resolvedStyle.left;
        float curTop = _confirm.resolvedStyle.top;
        float left = curLeft, top = curTop;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            left = Random.Range(8f, Mathf.Max(9f, aw - bw - 8f));
            top = Random.Range(40f, Mathf.Max(41f, ah - bh - 8f));
            if (Mathf.Abs(left - curLeft) > bw * 0.6f) break;
        }
        _confirm.style.left = left;
        _confirm.style.top = top;

        _confirm.AddToClassList("confirm-button--dodge");
        _confirm.schedule.Execute(() => _confirm.RemoveFromClassList("confirm-button--dodge")).ExecuteLater(220);

        _taunt.text = _dodgesLeft == 0 ? "Fine. You win. Click it." : Pick(ConfirmTaunts);
        Sfx(SfxId.Dodge);
    }

    private void OnConfirmClicked()
    {
        if (!CanPlay() || _freqDone || _dodgesLeft > 0) return;

        if (!_freqLanded || !FrequencyLocked(_slingFreq))
        {
            _taunt.text = "Land the slingshot on target first!";
            if (game != null) game.AddStrike("Confirmed an unaligned frequency");
            return;
        }

        _freqDone = true;
        _slingTrack.SetEnabled(false);
        _confirm.SetEnabled(false);
        _taunt.text = "...oh. Nice shot.";
        _freqStatus.text = "Signal: LOCKED & VERIFIED.";
        CompleteModule(DefuseModule.Frequency);
    }

    private void RefreshChromaTiles()
    {
        string needed = _chromaSequence[Mathf.Clamp(_chromaStep, 0, 3)];
        int guaranteedA = Random.Range(0, 9);
        int guaranteedB;
        do { guaranteedB = Random.Range(0, 9); } while (guaranteedB == guaranteedA);

        for (int i = 0; i < 9; i++)
        {
            int bgIdx;
            int wordIdx;

            if (i == guaranteedA || i == guaranteedB)
            {
                int targetIdx = System.Array.IndexOf(ChromaNames, needed);
                if (_chromaMatchColor)
                {
                    bgIdx = targetIdx;
                    do { wordIdx = Random.Range(0, ChromaNames.Length); } while (wordIdx == bgIdx);
                }
                else
                {
                    wordIdx = targetIdx;
                    do { bgIdx = Random.Range(0, ChromaNames.Length); } while (bgIdx == wordIdx);
                }
            }
            else
            {
                bgIdx = Random.Range(0, ChromaNames.Length);
                do { wordIdx = Random.Range(0, ChromaNames.Length); } while (wordIdx == bgIdx);
            }

            _tileBgColor[i] = ChromaNames[bgIdx];
            _tileWord[i] = ChromaNames[wordIdx];

            Button tile = _chromaTiles[i];
            tile.text = _tileWord[i];
            tile.style.backgroundColor = ChromaPalette[bgIdx];
            tile.style.color = (bgIdx == 2 || bgIdx == 3) ? InkColor : Color.white;
        }
    }

    private void UpdateChromaProgress()
    {
        string[] shown = new string[4];
        for (int i = 0; i < 4; i++)
            shown[i] = i < _chromaStep ? _chromaSequence[i] : "_";
        _chromaProgressLabel.text = "Matched: " + string.Join(" > ", shown);
    }

    private void OnChromaTileClicked(int i)
    {
        if (!CanPlay() || _chromaDone) return;

        string chosen = _chromaMatchColor ? _tileBgColor[i] : _tileWord[i];
        if (chosen == _chromaSequence[_chromaStep])
        {
            _chromaStep++;
            Sfx(SfxId.KeyPress);
            UpdateChromaProgress();

            if (_chromaStep >= 4)
            {
                _chromaDone = true;
                foreach (Button tile in _chromaTiles) tile.SetEnabled(false);
                _chromaStatusLabel.text = "Pattern verified! Chroma lock disengaged.";
                CompleteModule(DefuseModule.Chroma);
            }
            else
            {
                Sfx(SfxId.KeysShuffle);
                RefreshChromaTiles();
            }
        }
        else
        {
            _chromaStep = 0;
            UpdateChromaProgress();
            RefreshChromaTiles();
            if (game != null) game.AddStrike("Wrong chroma tile");
        }
    }

    private void OnBigRedButtonClicked()
    {
        if (!CanPlay() || _bigButtonDone) return;

        _bigRedButton.style.borderBottomWidth = 4;
        _bigRedButton.schedule.Execute(() => { _bigRedButton.style.borderBottomWidth = 11; }).ExecuteLater(110);

        if (_buttonRequiredPresses == 0)
        {
            _buttonPressCount = 0;
            _buttonCountLabel.text = "Presses recorded: 0";
            _buttonStatusLabel.text = "The manual literally said DO NOT PRESS!";
            if (game != null) game.AddStrike("Pressed a forbidden red button");
            return;
        }

        _buttonPressCount++;
        _buttonCountLabel.text = "Presses recorded: " + _buttonPressCount;
        Sfx(SfxId.KeyPress);

        if (_buttonPressCount > _buttonRequiredPresses)
        {
            _buttonPressCount = 0;
            _buttonCountLabel.text = "Presses recorded: 0";
            _buttonStatusLabel.text = "Too many presses! Counter reset.";
            if (game != null) game.AddStrike("Pressed the red button too many times");
        }
    }

    private void OnBigButtonSubmitClicked()
    {
        if (!CanPlay() || _bigButtonDone) return;

        if (_buttonPressCount == _buttonRequiredPresses)
        {
            _bigButtonDone = true;
            _bigRedButton.SetEnabled(false);
            _bigButtonSubmit.SetEnabled(false);
            _buttonStatusLabel.text = "Button protocol verified!";
            CompleteModule(DefuseModule.BigButton);
        }
        else
        {
            _buttonPressCount = 0;
            _buttonCountLabel.text = "Presses recorded: 0";
            _buttonStatusLabel.text = "Wrong press count! Read SYS INFO carefully.";
            if (game != null) game.AddStrike("Submitted wrong red button press count");
        }
    }

    public void OnGameStarted(float overrideDelay = -1f)
    {
        if (_bootOverlay != null)
        {
            _bootOverlay.AddToClassList("overlay--hidden");
            _bootOverlay.AddToClassList("overlay--gone");
            _bootOverlay.style.display = DisplayStyle.None;
        }

        ResetTimers();
        SetStatus("Welcome! Please enjoy your stay. (You have 5 minutes.)");

        float delay = overrideDelay >= 0f ? overrideDelay : introRevealDelay;
        long delayMs = (long)(Mathf.Max(0f, delay) * 1000f);

        if (_shell != null && delayMs > 0)
        {
            _shell.schedule.Execute(() =>
            {
                if (game != null && game.State == GameState.Playing)
                {
                    _shell.style.display = DisplayStyle.Flex;
                    _shell.style.backgroundColor = new StyleColor(Color.clear);
                    _shell.style.backgroundImage = StyleKeyword.None;
                    if (_desktop != null)
                    {
                        _desktop.style.backgroundColor = new StyleColor(Color.clear);
                        _desktop.style.backgroundImage = StyleKeyword.None;
                    }
                    OpenWindow("keypad");
                }
            }).ExecuteLater(delayMs);
        }
        else
        {
            if (_shell != null)
            {
                _shell.style.display = DisplayStyle.Flex;
                _shell.style.backgroundColor = new StyleColor(Color.clear);
                _shell.style.backgroundImage = StyleKeyword.None;
            }
            if (_desktop != null)
            {
                _desktop.style.backgroundColor = new StyleColor(Color.clear);
                _desktop.style.backgroundImage = StyleKeyword.None;
            }
            OpenWindow("keypad");
        }
    }

    public void OnStrike(int strikes, string reason, bool fatal = false)
    {
        for (int i = 0; i < _strikes.Length; i++)
            _strikes[i].EnableInClassList("strike--used", i < strikes);
        if (fatal) return;

        SetStatus(Pick(StrikeLines));
        Shake(0.35f);
        GlitchBurst(0.25f);
        FlashScreen(true);
    }

    public void OnTimePenalty(string reason)
    {
        SetStatus("Penalty: " + reason + ". The timer noticed.");
        Shake(0.25f);
        FlashScreen(true);
    }

    public void OnTasksProgress(int done, int required)
    {
        SetStatus("Security check " + done + " of " + required + " passed. More are coming.");
    }

    public void OnModuleCompleted(DefuseModule module, int modulesDone, int pendingTasks)
    {
        FlashScreen(false);
        if (modulesDone >= 5 && pendingTasks > 0)
            SetStatus("Almost! " + pendingTasks + " security check(s) left. Watch for pop-ups.");
        else
            SetStatus("Module complete (" + modulesDone + "/5). The OS is furious.");
    }

    public void SetDanger(bool on)
    {
        _danger = on;
        if (on) SetStatus("Why is it so smoky in here? Anyway, you are doing GREAT.");
    }

    public void TriggerSnapshotFlash()
    {
        FlashScreen(false);
    }

    public void OnExplode()
    {
        if (_shell != null) _shell.style.display = DisplayStyle.None;
    }

    public void ShowResult(bool win, string subtitle)
    {
        if (!win)
        {
            if (_shell != null) _shell.style.display = DisplayStyle.None;
            _resultOverlay.RemoveFromClassList("result-overlay--win");
            _resultOverlay.RemoveFromClassList("result-overlay--lose");
            _resultOverlay.style.backgroundColor = new StyleColor(Color.clear);
            _resultOverlay.style.backgroundImage = StyleKeyword.None;
            _resultOverlay.style.justifyContent = Justify.FlexEnd;
            _resultOverlay.style.paddingTop = 0;
            _resultOverlay.style.paddingBottom = 48;
            _resultOverlay.style.borderTopWidth = 0;
            _resultOverlay.style.borderBottomWidth = 0;
            _resultOverlay.style.borderLeftWidth = 0;
            _resultOverlay.style.borderRightWidth = 0;

            _resultTitle.style.display = DisplayStyle.None;
            _resultSub.style.display = DisplayStyle.None;
        }
        else
        {
            _resultOverlay.EnableInClassList("result-overlay--win", true);
            _resultOverlay.EnableInClassList("result-overlay--lose", false);
            _resultTitle.style.display = DisplayStyle.Flex;
            _resultSub.style.display = DisplayStyle.Flex;
            _resultTitle.text = "DEFUSED!";
            _resultSub.text = subtitle;
        }

        _resultOverlay.AddToClassList("overlay--hidden");
        _resultOverlay.RemoveFromClassList("overlay--gone");
        _resultOverlay.schedule.Execute(() => _resultOverlay.RemoveFromClassList("overlay--hidden")).ExecuteLater(50);
    }

    private void CompleteModule(DefuseModule module)
    {
        Sfx(SfxId.Success);
        if (game != null) game.ReportModuleComplete(module);
    }

    private void SetStatus(string text)
    {
        if (_statusLabel != null) _statusLabel.text = text;
    }

    private void WobbleFakeProgress()
    {
        int pct = Random.Range(94, 100);
        _fakeProgressFill.style.width = Length.Percent(pct);
        _fakeProgressLabel.text = "Defusal progress: " + pct + "%";
    }

    private void FlashScreen(bool red)
    {
        _flash.EnableInClassList("fx-flash--red", red);
        _flash.AddToClassList("fx-flash--on");
        _flash.schedule.Execute(() => _flash.RemoveFromClassList("fx-flash--on")).ExecuteLater(60);
    }

    private void Shake(float duration)
    {
        if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
        _shakeRoutine = StartCoroutine(ShakeRoutine(duration));
    }

    private IEnumerator ShakeRoutine(float duration)
    {
        float end = Time.unscaledTime + duration;
        bool a = true;
        while (Time.unscaledTime < end)
        {
            _shell.EnableInClassList("fx-shake-a", a);
            _shell.EnableInClassList("fx-shake-b", !a);
            a = !a;
            yield return new WaitForSecondsRealtime(0.04f);
        }
        _shell.RemoveFromClassList("fx-shake-a");
        _shell.RemoveFromClassList("fx-shake-b");
    }

    private void GlitchBurst(float duration)
    {
        if (_glitchRoutine != null) StopCoroutine(_glitchRoutine);
        _glitchRoutine = StartCoroutine(GlitchRoutine(duration));
    }

    private IEnumerator GlitchRoutine(float duration)
    {
        float end = Time.unscaledTime + duration;
        bool a = true;
        _glitch.AddToClassList("fx-glitch--on");
        while (Time.unscaledTime < end)
        {
            for (int i = 0; i < 4; i++)
            {
                VisualElement bar = _glitch.Q<VisualElement>("glitch-bar-" + i);
                if (bar != null) bar.style.top = Random.Range(0f, 1000f);
            }
            _shell.EnableInClassList("fx-glitch-a", a);
            _shell.EnableInClassList("fx-glitch-b", !a);
            a = !a;
            yield return new WaitForSecondsRealtime(0.05f);
        }
        _glitch.RemoveFromClassList("fx-glitch--on");
        _shell.RemoveFromClassList("fx-glitch-a");
        _shell.RemoveFromClassList("fx-glitch-b");
    }

    private void ResetTimers()
    {
        _scrambleT = Rand(tabScrambleEvery);
        _lockT = Rand(tabLockEvery);
        _glitchT = Rand(glitchEvery);
        _tickerT = 6f;
        _progressT = 1.5f;
        _clockT = 2f;
        _ruleT = 9f;
    }

    private bool CanPlay()
    {
        return game != null && game.State == GameState.Playing;
    }

    private void Sfx(SfxId id)
    {
        if (game != null) game.PlaySfx(id);
    }

    private static float Rand(Vector2 range) { return Random.Range(range.x, range.y); }
    private static T Pick<T>(T[] items) { return items[Random.Range(0, items.Length)]; }

    private static string Reverse(string s)
    {
        char[] a = s.ToCharArray();
        System.Array.Reverse(a);
        return new string(a);
    }

    private float DeceptiveDoom(float p)
    {
        float warp = p + 0.035f * Mathf.Sin(p * Mathf.PI * _doomWaves);
        float jitter = (Mathf.PerlinNoise(Time.time * 1.7f, 3.3f) - 0.5f) * 0.05f * Mathf.Sin(p * Mathf.PI);
        return Mathf.Clamp01(warp + jitter);
    }
}