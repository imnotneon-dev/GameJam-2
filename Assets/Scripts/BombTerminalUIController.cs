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

    [Header("Puzzle tuning")]
    [SerializeField] private int confirmDodges = 4;
    [SerializeField] private float freqTolerance = 1.2f;

    [Header("Adversarial timing ")]
    [SerializeField] private Vector2 tabScrambleEvery = new Vector2(14f, 22f);
    [SerializeField] private Vector2 tabLockEvery = new Vector2(25f, 40f);
    [SerializeField] private Vector2 tabLockDuration = new Vector2(7f, 12f);
    [SerializeField] private Vector2 glitchEvery = new Vector2(12f, 22f);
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

    private static readonly string[] WinIds = { "keypad", "wires", "freq", "sysinfo" };
    private static readonly string[] WireColors = { "red", "blue", "green", "yellow", "purple" };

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
    private int _truthIndex, _cutCount;
    private bool _wiresDone;

    private Slider _freqSlider;
    private Label _freqReadout, _freqStatus, _freqTargetLabel, _taunt;
    private Button _confirm;
    private VisualElement _confirmArea;
    private float _freqTarget, _freqOffset;
    private int _dodgesLeft;
    private bool _freqDone;

    private float _scrambleT, _lockT, _glitchT, _tickerT, _progressT, _clockT, _ruleT, _ledT;
    private bool _danger;
    private Coroutine _shakeRoutine, _glitchRoutine;

    private void Start()
    {
        if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null) { Debug.LogError("BombTerminalUIController: assign the UIDocument.", this); enabled = false; return; }
        _root = uiDocument.rootVisualElement;

        BindShell();
        BindWindows();
        BindKeypad();
        BindWires();
        BindFrequency();
        BindOverlays();
        GeneratePuzzle();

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

        float real = game.RealTimeRemaining;
        _realTimerLabel.text = BombGameManager.FormatTime(real, false);
        _realTimerFill.style.width = Length.Percent(Mathf.Clamp01(real / game.RealTimeTotal) * 100f);
        _realTimerLabel.EnableInClassList("sys__real-timer--danger", _danger);

        if (game.State != GameState.Playing) return;

        float dt = Time.deltaTime * (1f + game.Difficulty01 * 0.8f);
        if ((_scrambleT -= dt) <= 0f) { _scrambleT = Rand(tabScrambleEvery); ScrambleTabs(); }
        if ((_lockT -= dt) <= 0f) { _lockT = Rand(tabLockEvery); LockRandomTab(); }
        if ((_glitchT -= dt) <= 0f) { _glitchT = Rand(glitchEvery); GlitchBurst(0.22f); }
        if ((_tickerT -= dt) <= 0f) { _tickerT = Random.Range(6f, 10f); SetStatus(Pick(StatusLines)); }
        if ((_progressT -= dt) <= 0f) { _progressT = 1.5f; WobbleFakeProgress(); }
        if ((_clockT -= dt) <= 0f) { _clockT = 2f; _clockLabel.text = Pick(FakeClocks); }
        if ((_ruleT -= dt) <= 0f) { _ruleT = 9f; if (!_wiresDone) _wireRuleLabel.text = Pick(WireRuleLies); }
        if ((_ledT -= dt) <= 0f) { _ledT = 1.2f; FlickerLed(); }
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
        for (int i = 0; i < 3; i++) _strikes[i] = _root.Q<VisualElement>("strike-" + i);
    }

    private void BindOverlays()
    {
        _bootOverlay = _root.Q<VisualElement>("boot-overlay");
        _resultOverlay = _root.Q<VisualElement>("result-overlay");
        _resultTitle = _root.Q<Label>("result-title");
        _resultSub = _root.Q<Label>("result-subtitle");

        _root.Q<Button>("boot-start-button").clicked += () => { if (game != null) game.StartGame(); };
        _root.Q<Button>("result-restart-button").clicked += () => { if (game != null) game.RestartGame(); };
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
        _wireRuleLabel.text = Pick(WireRuleLies);

        _freqTarget = Random.Range(15, 86);
        _freqOffset = (Random.value < 0.5f ? -1 : 1) * Random.Range(4, 10);
        _dodgesLeft = confirmDodges;
        UpdateFrequency(_freqSlider.value);

        _root.Q<Label>("manual-code").text =
            "Override code: take the SERIAL number from the Wires window and read its digits BACKWARDS.";
        _root.Q<Label>("manual-wires").text =
            "Wires: ignore the rule shown in the Wires window. Cut the ONE wire whose label matches its real colour.";
        _root.Q<Label>("manual-freq").text =
            "Frequency: the target is " + _freqTarget.ToString("0") + " MHz. The readout is known to be off by "
            + _freqOffset.ToString("+0;-0") + " MHz, so aim the READOUT at "
            + (_freqTarget + _freqOffset).ToString("0") + ".";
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

        if (i == _truthIndex)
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

    private void FlickerLed()
    {
        if (_wiresDone) return;
        VisualElement led = _leds[Random.Range(0, _leds.Length)];
        led.RemoveFromClassList("led--on");
        led.RemoveFromClassList("led--off");
        led.RemoveFromClassList("led--warn");
        led.AddToClassList(Pick(new[] { "led--on", "led--off", "led--warn" }));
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

        _freqSlider.RegisterValueChangedCallback(evt => UpdateFrequency(evt.newValue));
        _confirm.RegisterCallback<PointerEnterEvent>(_ => TryDodge());
        _confirm.clicked += OnConfirmClicked;
    }

    private bool FrequencyLocked(float sliderValue)
    {
        return Mathf.Abs(sliderValue - _freqTarget) <= freqTolerance;
    }

    private void UpdateFrequency(float sliderValue)
    {
        _freqReadout.text = (sliderValue + _freqOffset).ToString("000.0") + " MHz";
        _freqStatus.text = FrequencyLocked(sliderValue)
            ? "Signal: suspiciously perfect."
            : "Signal: perfectly fine (the readout never lies)";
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

        if (!FrequencyLocked(_freqSlider.value))
        {
            _taunt.text = "Frequency not aligned. Impressive.";
            if (game != null) game.AddStrike("Confirmed an unaligned frequency");
            return;
        }

        _freqDone = true;
        _freqSlider.SetEnabled(false);
        _confirm.SetEnabled(false);
        _taunt.text = "...oh. It worked?";
        CompleteModule(DefuseModule.Frequency);
    }
    public void OnGameStarted()
    {
        _bootOverlay.AddToClassList("overlay--hidden");
        _bootOverlay.schedule.Execute(() => _bootOverlay.AddToClassList("overlay--gone")).ExecuteLater(400);
        ResetTimers();
        OpenWindow("keypad");
        SetStatus("Welcome! Please enjoy your stay. (You have 5 minutes.)");
    }

    public void OnStrike(int strikes, string reason)
    {
        for (int i = 0; i < _strikes.Length; i++)
            _strikes[i].EnableInClassList("strike--used", i < strikes);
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
        if (modulesDone >= 3 && pendingTasks > 0)
            SetStatus("Almost! " + pendingTasks + " security check(s) left. Watch for pop-ups.");
        else
            SetStatus("Module complete (" + modulesDone + "/3). The OS is furious.");
    }

    public void SetDanger(bool on)
    {
        _danger = on;
        if (on) SetStatus("Why is it so smoky in here? Anyway, you are doing GREAT.");
    }

    public void OnExplode()
    {
        FlashScreen(false);
        Shake(1.2f);
        GlitchBurst(0.8f);
    }

    public void ShowResult(bool win, string subtitle)
    {
        _resultOverlay.EnableInClassList("result-overlay--win", win);
        _resultOverlay.EnableInClassList("result-overlay--lose", !win);
        _resultTitle.text = win ? "DEFUSED!" : "BOOM!";
        _resultSub.text = subtitle;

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
        _ledT = 1.2f;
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
}