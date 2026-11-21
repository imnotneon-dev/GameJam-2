using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

public enum PopupKind { Virus, Ad, DoubleNegative, Captcha, FakeCaptcha, Password, Cookie, Update, Error }
public enum CloseStyle { Normal, Tiny, Ghost, Runner, Countdown, Decoy, TripleClick }

public class AdversarialPopupManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UIDocument uiDocument;
    [SerializeField] private VisualTreeAsset popupTemplate;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip popupChime;
    [SerializeField] private AudioClip errorBuzzer;
    [SerializeField] private AudioClip clickSfx;
    [SerializeField] private AudioClip successSfx;

    [Header("Spawning")]
    [SerializeField] private bool autoStart = true;
    [SerializeField] private float firstDelay = 1.5f;
    [SerializeField] private Vector2 spawnInterval = new Vector2(2.5f, 5.5f);
    [SerializeField] private int maxOpen = 7;
    [SerializeField, Range(0f, 1f)] private float difficulty = 0.2f;

    [Header("Task pop-ups")]
    [SerializeField] private int tasksRequired = 3;

    [Header("Testing")]
    [SerializeField] private bool hideOverlaysOnStart = true;

    public event Action<string> OnPenalty;
    public event Action<int, int> OnTaskProgress;
    public event Action OnAllTasksCompleted;
    public event Action<bool> OnBlockingChanged;

    public int TasksRequired => tasksRequired;
    public int TasksCompleted => _tasksCompleted;
    public bool HasBlockingPopup => _blocking;

    private class Popup
    {
        public VisualElement Root;
        public VisualElement Content;
        public VisualElement Buttons;
        public Label Message;
        public PopupKind Kind;
        public bool Blocking;
        public bool IsTask;
        public bool Done;
    }

    private readonly List<Popup> _open = new List<Popup>();
    private VisualElement _layer;
    private VisualElement _blocker;
    private bool _spawning;
    private bool _blocking;
    private float _spawnTimer;
    private int _tasksCompleted;

    private static readonly PopupKind[] TaskKinds =
        { PopupKind.DoubleNegative, PopupKind.Captcha, PopupKind.FakeCaptcha, PopupKind.Password };
    private static readonly PopupKind[] FillerKinds =
        { PopupKind.Virus, PopupKind.Ad, PopupKind.Ad, PopupKind.Cookie, PopupKind.Update, PopupKind.Virus };

    private static readonly Color[] TilePalette =
    {
        new Color(0.30f, 0.79f, 0.94f), new Color(1.00f, 0.82f, 0.25f), new Color(0.24f, 0.86f, 0.59f),
        new Color(1.00f, 0.55f, 0.26f), new Color(0.78f, 0.70f, 1.00f)
    };
    private void Start()
    {
        if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null || popupTemplate == null)
        {
            Debug.LogError("AdversarialPopupManager: assign the UIDocument and the PopupWindow.uxml template.", this);
            enabled = false;
            return;
        }

        VisualElement root = uiDocument.rootVisualElement;
        _layer = root.Q<VisualElement>("popup-layer");
        _blocker = root.Q<VisualElement>("popup-blocker");
        if (_layer == null)
        {
            Debug.LogError("AdversarialPopupManager: #popup-layer not found. Is BombTerminal.uxml the document's source?", this);
            enabled = false;
            return;
        }

        if (hideOverlaysOnStart)
        {
            root.Q<VisualElement>("boot-overlay")?.AddToClassList("overlay--gone");
            root.Q<VisualElement>("result-overlay")?.AddToClassList("overlay--gone");
        }

        if (autoStart) StartSpawning(firstDelay);
    }

    private void Update()
    {
        if (!_spawning || _layer == null) return;

        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer > 0f) return;

        _spawnTimer = NextInterval();
        if (_open.Count >= maxOpen) return;

        SpawnKind(PickKind());
        if (_open.Count < maxOpen && Random.value < difficulty * 0.35f) SpawnKind(PickKind());
    }

    public void StartSpawning(float delay = -1f)
    {
        _spawning = true;
        _spawnTimer = delay >= 0f ? delay : NextInterval();
    }

    public void StopSpawning() { _spawning = false; }
    public void SetDifficulty(float value01) { difficulty = Mathf.Clamp01(value01); }

    public void CloseAll()
    {
        foreach (Popup p in new List<Popup>(_open)) Close(p);
    }
    public void ConfigureAudio(AudioSource source, AudioClip chime, AudioClip buzzer, AudioClip click, AudioClip successClip)
    {
        if (sfxSource == null) sfxSource = source;
        if (popupChime == null) popupChime = chime;
        if (errorBuzzer == null) errorBuzzer = buzzer;
        if (clickSfx == null) clickSfx = click;
        if (successSfx == null) successSfx = successClip;
    }

    public void ResetTasks()
    {
        _tasksCompleted = 0;
        OnTaskProgress?.Invoke(0, tasksRequired);
    }
    public void SpawnError(string title, string message)
    {
        if (_layer == null) return;
        Popup p = Spawn(PopupKind.Error, title, message);
        p.Buttons.Add(MakeButton("OK", "popup__button--yes", () => Close(p)));
        Play(errorBuzzer);
    }

    public void SpawnKind(PopupKind kind)
    {
        if (_layer == null || _open.Count >= 12) return; 
        switch (kind)
        {
            case PopupKind.Virus: BuildVirus(); break;
            case PopupKind.Ad: BuildAd(); break;
            case PopupKind.DoubleNegative: BuildDoubleNegative(); break;
            case PopupKind.Captcha: BuildCaptcha(); break;
            case PopupKind.FakeCaptcha: BuildFakeCaptcha(); break;
            case PopupKind.Password: BuildPassword(); break;
            case PopupKind.Cookie: BuildCookie(); break;
            case PopupKind.Update: BuildUpdate(); break;
            default: SpawnError("Error", "Something went wrong. Something always does."); break;
        }
    }

    [ContextMenu("Spawn Random Popup")]
    private void DebugSpawn() { SpawnKind(PickKind()); }
    private float NextInterval()
    {
        float a = Random.Range(spawnInterval.x, spawnInterval.y);
        return Mathf.Lerp(a, a * 0.4f, difficulty);
    }

    private PopupKind PickKind()
    {
        int openTasks = 0;
        foreach (Popup p in _open) if (p.IsTask) openTasks++;
        bool needTask = _tasksCompleted + openTasks < tasksRequired;
        if (needTask && Random.value < 0.45f) return Pick(TaskKinds);
        return Pick(FillerKinds);
    }

    private CloseStyle PickCloseStyle(PopupKind kind)
    {
        switch (kind)
        {
            case PopupKind.Update: return CloseStyle.Countdown;
            case PopupKind.Error: return CloseStyle.Normal;
            case PopupKind.Ad:
                return Pick(new[] { CloseStyle.Decoy, CloseStyle.Tiny, CloseStyle.Ghost, CloseStyle.Runner });
        }
        if (Random.value > 0.3f + difficulty * 0.5f) return CloseStyle.Normal;
        return Pick(new[] { CloseStyle.Tiny, CloseStyle.Ghost, CloseStyle.Runner, CloseStyle.TripleClick, CloseStyle.Countdown });
    }

    private static bool IsBlocking(PopupKind k)
    {
        return k == PopupKind.Virus || k == PopupKind.DoubleNegative || k == PopupKind.Captcha
            || k == PopupKind.FakeCaptcha || k == PopupKind.Password;
    }

    private static bool IsTask(PopupKind k)
    {
        return k == PopupKind.DoubleNegative || k == PopupKind.Captcha
            || k == PopupKind.FakeCaptcha || k == PopupKind.Password;
    }

    private static string StyleClass(PopupKind k)
    {
        switch (k)
        {
            case PopupKind.Ad: return "ad";
            case PopupKind.DoubleNegative: return "confirm";
            case PopupKind.Captcha:
            case PopupKind.FakeCaptcha: return "captcha";
            case PopupKind.Password: return "password";
            case PopupKind.Cookie: return "cookie";
            case PopupKind.Update: return "update";
            default: return "virus";
        }
    }
    private Popup Spawn(PopupKind kind, string title, string message)
    {
        VisualElement root = popupTemplate.Instantiate().Q<VisualElement>("popup");
        var p = new Popup
        {
            Root = root,
            Content = root.Q<VisualElement>("popup-content"),
            Buttons = root.Q<VisualElement>("popup-buttons"),
            Message = root.Q<Label>("popup-message"),
            Kind = kind,
            Blocking = IsBlocking(kind),
            IsTask = IsTask(kind)
        };

        bool wide = kind == PopupKind.Virus || kind == PopupKind.Ad;
        root.AddToClassList("popup--" + StyleClass(kind));
        if (wide) root.AddToClassList("popup--wide");
        root.AddToClassList("popup--enter");

        root.Q<Label>("popup-title").text = title;
        p.Message.text = message;
        p.Message.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;

        _layer.Add(root); 
        PlaceRandomly(root, wide ? 520f : 400f);

        root.RegisterCallback<PointerDownEvent>(_ => root.BringToFront(), TrickleDown.TrickleDown);
        MakeDraggable(p, kind == PopupKind.Ad ? 0.35f : 1f); 
        ConfigureClose(p, PickCloseStyle(kind));

        _open.Add(p);
        root.schedule.Execute(() => root.RemoveFromClassList("popup--enter")).ExecuteLater(40);

        Play(popupChime);
        RefreshBlocking();
        return p;
    }

    private void PlaceRandomly(VisualElement root, float width)
    {
        float w = _layer.resolvedStyle.width;
        float h = _layer.resolvedStyle.height;
        if (float.IsNaN(w) || w < 100f) w = 1920f;
        if (float.IsNaN(h) || h < 100f) h = 1080f;

        float left = Random.Range(10f, Mathf.Max(11f, w - width - 10f));
        float top = Random.Range(10f, Mathf.Max(11f, h - 340f));
        root.style.left = left;
        root.style.top = top;

        EventCallback<GeometryChangedEvent> clamp = null;
        clamp = e =>
        {
            root.UnregisterCallback(clamp);
            float lw = _layer.resolvedStyle.width;
            float lh = _layer.resolvedStyle.height;
            if (float.IsNaN(lw) || float.IsNaN(lh)) return;
            root.style.left = Mathf.Clamp(left, 0f, Mathf.Max(0f, lw - e.newRect.width));
            root.style.top = Mathf.Clamp(top, 0f, Mathf.Max(0f, lh - e.newRect.height));
        };
        root.RegisterCallback(clamp);
    }
    private void MakeDraggable(Popup p, float follow)
    {
        VisualElement bar = p.Root.Q<VisualElement>("popup-titlebar");
        bool dragging = false;
        int pointerId = -1;
        Vector2 offset = Vector2.zero;

        bar.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button != 0 || e.target is Button) return;
            dragging = true;
            pointerId = e.pointerId;
            bar.CapturePointer(pointerId);
            p.Root.BringToFront();
            p.Root.AddToClassList("popup--dragging");
            Vector2 local = _layer.WorldToLocal(e.position);
            offset = local - new Vector2(p.Root.resolvedStyle.left, p.Root.resolvedStyle.top);
            e.StopPropagation();
        });

        bar.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (!dragging || !bar.HasPointerCapture(pointerId)) return;
            Vector2 target = _layer.WorldToLocal(e.position) - offset;
            p.Root.style.left = Mathf.Lerp(p.Root.resolvedStyle.left, target.x, follow);
            p.Root.style.top = Mathf.Lerp(p.Root.resolvedStyle.top, target.y, follow);
        });

        bar.RegisterCallback<PointerUpEvent>(e =>
        {
            if (!dragging) return;
            dragging = false;
            if (bar.HasPointerCapture(pointerId)) bar.ReleasePointer(pointerId);
            p.Root.RemoveFromClassList("popup--dragging");
        });

        bar.RegisterCallback<PointerCaptureOutEvent>(_ =>
        {
            dragging = false;
            p.Root.RemoveFromClassList("popup--dragging");
        });
    }
    private void ConfigureClose(Popup p, CloseStyle style)
    {
        Button close = p.Root.Q<Button>("popup-close");

        switch (style)
        {
            case CloseStyle.Normal:
                close.clicked += () => Close(p);
                break;

            case CloseStyle.Tiny:
                close.AddToClassList("popup__close--tiny");
                close.text = "x";
                close.clicked += () => Close(p);
                break;

            case CloseStyle.Ghost:
                close.AddToClassList("popup__close--ghost");
                close.clicked += () => Close(p);
                break;

            case CloseStyle.Runner:
                {
                    int runsLeft = 3;
                    close.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        if (runsLeft <= 0) return;
                        runsLeft--;
                        close.style.translate = new Translate(-Random.Range(60f, 330f), Random.Range(0f, 110f));
                        Play(clickSfx, 0.5f);
                    });
                    close.clicked += () => Close(p);
                    break;
                }

            case CloseStyle.Countdown:
                {
                    int c = 3;
                    close.SetEnabled(false);
                    close.text = c.ToString();
                    close.schedule.Execute(() =>
                    {
                        c--;
                        if (c <= 0) { close.text = "X"; close.SetEnabled(true); }
                        else close.text = c.ToString();
                    }).Every(1000).Until(() => c <= 0);
                    close.clicked += () => Close(p);
                    break;
                }

            case CloseStyle.Decoy:
                {
                    close.AddToClassList("popup__close--decoy");
                    close.clicked += () =>
                    {
                        Play(errorBuzzer);
                        SpawnKind(PopupKind.Ad);
                        SpawnKind(PopupKind.Ad);
                    };
                    Button real = MakeButton("x", "popup__button--tiny", () => Close(p));
                    p.Buttons.Add(real);
                    break;
                }

            case CloseStyle.TripleClick:
                {
                    int left = 3;
                    close.text = left.ToString();
                    close.clicked += () =>
                    {
                        left--;
                        if (left <= 0) Close(p);
                        else close.text = left.ToString();
                    };
                    break;
                }
        }
    }

    private void Close(Popup p)
    {
        if (p == null || p.Done) return;
        p.Done = true;
        _open.Remove(p);

        p.Root.pickingMode = PickingMode.Ignore;
        p.Root.AddToClassList("popup--exit");
        p.Root.schedule.Execute(() => p.Root.RemoveFromHierarchy()).ExecuteLater(230);

        Play(clickSfx, 0.6f);
        RefreshBlocking();
    }

    private void CompleteTask(Popup p)
    {
        if (p.Done) return;
        Play(successSfx);
        _tasksCompleted++;
        OnTaskProgress?.Invoke(_tasksCompleted, tasksRequired);
        Close(p);
        if (_tasksCompleted >= tasksRequired) OnAllTasksCompleted?.Invoke();
    }

    private void Penalize(Popup p, string reason)
    {
        Play(errorBuzzer);
        ShakePopup(p.Root);
        OnPenalty?.Invoke(reason);
    }

    private void ShakePopup(VisualElement el)
    {
        el.AddToClassList("popup--shake");
        el.schedule.Execute(() => el.RemoveFromClassList("popup--shake")).ExecuteLater(140);
    }

    private void RefreshBlocking()
    {
        bool any = false;
        foreach (Popup q in _open) if (q.Blocking) { any = true; break; }

        _blocker?.EnableInClassList("popup-blocker--active", any);
        if (any != _blocking)
        {
            _blocking = any;
            OnBlockingChanged?.Invoke(any);
        }
    }
    private void BuildVirus()
    {
        string[] titles = { "!! VIRUS ALERT !!", "Antivirus Pro 2007", "SECURITY WARNING" };
        int n = Random.Range(1200, 9999);
        Popup p = Spawn(PopupKind.Virus, Pick(titles), n + " viruses detected on this laptop! (And a toaster.)");

        VisualElement bar = MakeProgress(out VisualElement fill);
        p.Content.Add(bar);
        RunProgress(fill, 6f, true, null);
        p.Content.Add(MakeText("Scanning your feelings...", true));

        p.Buttons.Add(MakeButton("CLEAN NOW", "popup__button--yes", () =>
        {
            Play(errorBuzzer);
            OnPenalty?.Invoke("Clicked CLEAN NOW");
            SpawnKind(PopupKind.Ad);
            SpawnKind(PopupKind.Ad);
        }));
        p.Buttons.Add(MakeButton("Ignore (risky)", "popup__button--no", () => Close(p)));
    }

    private void BuildAd()
    {
        string[] titles = { "CONGRATULATIONS!!!", "Hot singles in your area", "FREE RAM DOWNLOAD", "You are visitor #1,000,000" };
        string[] texts =
        {
            "YOU WON!!!\n1,000,000 SPAMBUCKS", "DOWNLOAD MORE RAM\nNOW 100% FREE", "LOCAL BOMBS\nWANT TO MEET YOU", "1 WEIRD TRICK\nDEFUSERS HATE"
        };
        Popup p = Spawn(PopupKind.Ad, Pick(titles), "");

        var banner = new Label(Pick(texts));
        banner.AddToClassList("popup__ad");
        banner.schedule.Execute(() => banner.ToggleInClassList("popup__ad--alt")).Every(250);
        p.Content.Add(banner);

        p.Buttons.Add(MakeButton("CLAIM NOW", "popup__button--yes", () => SpawnKind(PopupKind.Ad)));
        p.Buttons.Add(MakeButton("No thanks", "popup__button--tiny", () => Close(p)));
    }

    private void BuildDoubleNegative()
    {
        string[][] sets =
        {
            new[] { "Cancel Defusal?", "Yes", "Also Yes" },
            new[] { "Do you not want to not cancel the defusal?", "No", "Yes (but no)" },
            new[] { "Are you unsure you don't want to keep not defusing?", "Maybe", "Definitely Maybe" },
            new[] { "Abort the abort of the abort sequence?", "Yes", "Yes, abort" }
        };
        string[] s = Pick(sets);

        Popup p = Spawn(PopupKind.DoubleNegative, "Please Confirm Your Confirmation", s[0]);
        p.Content.Add(MakeText("(Both buttons do the same thing. Probably.)", true));
        p.Buttons.Add(MakeButton(s[1], "popup__button--yes", () => CompleteTask(p)));
        p.Buttons.Add(MakeButton(s[2], "popup__button--no", () => CompleteTask(p)));
    }

    private void BuildCaptcha()
    {
        Popup p = Spawn(PopupKind.Captcha, "Prove you are not a robot", "Select ALL tiles that contain a NUMBER.");

        var grid = new VisualElement();
        grid.AddToClassList("captcha-grid");
        p.Content.Add(grid);

        var isNumber = new List<bool>();
        var selected = new List<bool>();

        void Fill()
        {
            grid.Clear();
            isNumber.Clear();
            selected.Clear();

            const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string digits = "0123456789";
            var flags = new bool[9];
            int numCount = Random.Range(2, 5);
            int placed = 0;
            while (placed < numCount)
            {
                int i = Random.Range(0, 9);
                if (!flags[i]) { flags[i] = true; placed++; }
            }

            for (int i = 0; i < 9; i++)
            {
                int idx = i;
                char c = flags[i] ? digits[Random.Range(0, digits.Length)] : letters[Random.Range(0, letters.Length)];
                var tile = new Label(c.ToString());
                tile.AddToClassList("captcha-tile");
                tile.style.backgroundColor = TilePalette[Random.Range(0, TilePalette.Length)];
                tile.RegisterCallback<ClickEvent>(_ =>
                {
                    selected[idx] = !selected[idx];
                    tile.EnableInClassList("captcha-tile--selected", selected[idx]);
                    Play(clickSfx, 0.5f);
                });
                grid.Add(tile);
                isNumber.Add(flags[i]);
                selected.Add(false);
            }
        }

        Fill();

        p.Buttons.Add(MakeButton("VERIFY", "popup__button--yes", () =>
        {
            bool ok = true;
            for (int i = 0; i < isNumber.Count; i++) if (selected[i] != isNumber[i]) ok = false;
            if (ok) CompleteTask(p);
            else { Penalize(p, "Failed captcha"); Fill(); }
        }));
    }

    private void BuildFakeCaptcha()
    {
        Popup p = Spawn(PopupKind.FakeCaptcha, "Security Check", "Tick the box to prove you are human.");

        var row = new VisualElement();
        row.AddToClassList("captcha-check");
        var box = new VisualElement();
        box.AddToClassList("captcha-check__box");
        var label = new Label("I am not a robot");
        label.AddToClassList("popup__text");
        row.Add(box);
        row.Add(label);
        p.Content.Add(row);

        Label status = MakeText("", true);
        p.Content.Add(status);

        int clicks = 0;
        bool failedOnce = false;
        bool busy = false;

        box.RegisterCallback<ClickEvent>(_ =>
        {
            if (busy) return;
            clicks++;
            if (clicks <= 2)
            {
                box.style.translate = new Translate(Random.Range(60f, 230f), Random.Range(-4f, 4f));
                status.text = clicks == 1 ? "Too slow." : "Almost...";
                Play(clickSfx, 0.5f);
                return;
            }

            box.style.translate = new Translate(0f, 0f);
            busy = true;
            box.AddToClassList("captcha-check__box--on");
            status.text = "Verifying...";

            VisualElement bar = MakeProgress(out VisualElement fill);
            p.Content.Add(bar);
            RunProgress(fill, 1.6f, false, () =>
            {
                bar.RemoveFromHierarchy();
                if (!failedOnce)
                {
                    failedOnce = true;
                    status.text = "Verification failed. Please try again.";
                    box.RemoveFromClassList("captcha-check__box--on");
                    clicks = 0;
                    busy = false;
                    Play(errorBuzzer);
                }
                else
                {
                    CompleteTask(p);
                }
            });
        });
    }

    private void BuildPassword()
    {
        string[] words = { "BANANA", "DEFUSE", "TOASTER", "BOOMBOOM", "HUNTER" };
        string word = Pick(words);
        string target = Reverse(word);

        Popup p = Spawn(PopupKind.Password, "Admin Login Required", "Type the password BACKWARDS to continue.");
        p.Content.Add(MakeText("Password: " + word, false));

        var field = new TextField();
        field.AddToClassList("popup__field");
        field.maxLength = 16;
        p.Content.Add(field);
        p.Content.Add(MakeText("Password strength: 3 / 100", true));

        void Submit()
        {
            if (field.value.Trim().ToUpperInvariant() == target) CompleteTask(p);
            else { Penalize(p, "Wrong password"); field.value = ""; }
        }

        field.RegisterCallback<KeyDownEvent>(e =>
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                Submit();
                e.StopPropagation();
            }
        }, TrickleDown.TrickleDown);

        p.Buttons.Add(MakeButton("SUBMIT", "popup__button--yes", Submit));
        field.schedule.Execute(() => field.Focus()).ExecuteLater(200);
    }

    private void BuildCookie()
    {
        Popup p = Spawn(PopupKind.Cookie, "We value your privacy",
            "We use cookies. And your data. And your cat's data.");
        Label note = MakeText("", true);
        p.Content.Add(note);

        p.Buttons.Add(MakeButton("Accept All", "popup__button--yes", () => Close(p)));
        p.Buttons.Add(MakeButton("Reject All", "popup__button--no", () => note.text = "Rejecting is a Premium feature."));
        p.Buttons.Add(MakeButton("Manage", "", () =>
        {
            note.text = "Loading preferences...";
            SpawnKind(PopupKind.Update);
        }));
    }

    private void BuildUpdate()
    {
        Popup p = Spawn(PopupKind.Update, "System Update",
            "Installing update 1 of 9,999. Do not turn off your bomb.");
        VisualElement bar = MakeProgress(out VisualElement fill);
        p.Content.Add(bar);
        RunProgress(fill, 8f, true, null);
        p.Content.Add(MakeText("Time remaining: about 3 years", true));
    }

    private Button MakeButton(string text, string variantClass, Action onClick)
    {
        var b = new Button(() =>
        {
            Play(clickSfx, 0.7f);
            onClick?.Invoke();
        })
        { text = text };
        b.AddToClassList("popup__button");
        if (!string.IsNullOrEmpty(variantClass)) b.AddToClassList(variantClass);
        return b;
    }

    private static Label MakeText(string text, bool small)
    {
        var l = new Label(text);
        l.AddToClassList("popup__text");
        if (small) l.AddToClassList("popup__text--small");
        return l;
    }

    private static VisualElement MakeProgress(out VisualElement fill)
    {
        var bar = new VisualElement();
        bar.AddToClassList("popup__progress");
        fill = new VisualElement();
        fill.AddToClassList("popup__progress-fill");
        bar.Add(fill);
        return bar;
    }

    private static void RunProgress(VisualElement fill, float seconds, bool loop, Action onDone)
    {
        float t = 0f;
        bool done = false;
        fill.schedule.Execute(() =>
        {
            t += 0.1f;
            float k = Mathf.Clamp01(t / seconds);
            fill.style.width = Length.Percent(k * 100f);
            if (k >= 1f)
            {
                if (loop) t = 0f;
                else if (!done) { done = true; onDone?.Invoke(); }
            }
        }).Every(100).Until(() => done);
    }

    private void Play(AudioClip clip, float volume = 1f)
    {
        if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, volume);
    }

    private static T Pick<T>(T[] items) { return items[Random.Range(0, items.Length)]; }

    private static string Reverse(string s)
    {
        char[] a = s.ToCharArray();
        Array.Reverse(a);
        return new string(a);
    }
}