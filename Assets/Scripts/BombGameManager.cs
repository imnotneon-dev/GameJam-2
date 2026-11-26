using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

public enum GameState { Boot, Playing, Won, Lost }
public enum DefuseModule { Keypad, Wires, Frequency, Chroma, BigButton }
public enum SfxId
{
    PopupChime, ErrorBuzzer, UiHover, UiClick, Dodge, KeyPress, KeysShuffle,
    WireSnip, Spark, Success, Victory, Explosion
}

public class BombGameManager : MonoBehaviour
{
    [Header("Rules")]
    [SerializeField] private float realTimeSeconds = 180f;
    [SerializeField] private float introDuration = 3f;
    [SerializeField] private int maxStrikes = 3;
    [SerializeField] private float strikePenaltySeconds = 15f;
    [SerializeField] private float popupPenaltySeconds = 8f;
    [SerializeField] private float lowTimeThreshold = 30f;
    [SerializeField] private float fakeTimerSpeed = 7.3f;

    [Header("Scene references")]
    [SerializeField] private BombTerminalUIController ui;
    [SerializeField] private AdversarialPopupManager popups;
    [SerializeField] private CameraMovement cameraFx;
    [SerializeField] private Animator cameraRigAnimator;
    [SerializeField] private Light warningLight;
    [SerializeField] private float warningLightMax = 6f;

    [Header("Particles")]
    [SerializeField] private ParticleSystem sparksWire;
    [SerializeField] private ParticleSystem sparksError;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private ParticleSystem explosion;
    [SerializeField] private ParticleSystem[] extraExplosions;

    [Header("Explosion Snapshot")]
    [SerializeField] private float snapshotFreezeDelay = 0.32f;
    [SerializeField] private float cameraPullbackDuration = 0.28f;
    [SerializeField] private Transform laptopRoot;
    [SerializeField] private Transform[] explodeRoots;
    [SerializeField] private bool scatterEnvironment = true;
    [SerializeField] private float debrisExplosionForce = 8.5f;
    [SerializeField] private float debrisExplosionRadius = 12f;

    [Header("Audio sources (auto-created if empty)")]
    [SerializeField] private AudioSource sfxUi;
    [SerializeField] private AudioSource sfxWorld;
    [SerializeField] private AudioSource tickSource;
    [SerializeField] private AudioSource musicSource;

    [Header("Clips (empty = generated beep)")]
    [SerializeField] private AudioClip popupChime;
    [SerializeField] private AudioClip errorBuzzer;
    [SerializeField] private AudioClip uiHover;
    [SerializeField] private AudioClip uiClick;
    [SerializeField] private AudioClip dodge;
    [SerializeField] private AudioClip keyPress;
    [SerializeField] private AudioClip keysShuffle;
    [SerializeField] private AudioClip wireSnip;
    [SerializeField] private AudioClip spark;
    [SerializeField] private AudioClip success;
    [SerializeField] private AudioClip victory;
    [SerializeField] private AudioClip explosionClip;
    [SerializeField] private AudioClip tickClip;
    [SerializeField] private AudioClip musicLoop;

    public GameState State { get; private set; } = GameState.Boot;
    public float RealTimeRemaining { get; private set; }
    public float RealTimeTotal => realTimeSeconds;
    public float FakeTimeSeconds { get; private set; } = 60f;
    public int Strikes { get; private set; }
    public int MaxStrikes => maxStrikes;
    public float Difficulty01 =>
        State == GameState.Playing ? Mathf.Clamp01(1f - RealTimeRemaining / realTimeSeconds) : 0f;

    private readonly bool[] _modulesDone = new bool[5];
    private readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
    private float _elapsed;
    private float _introRemaining;
    private float _tickTimer;
    private bool _lowTime;
    private string _loseReason = "";

    private void Awake()
    {
        Time.timeScale = 1f;

        if (sfxUi == null) sfxUi = NewSource("SFX_UI (auto)", 0f);
        if (sfxWorld == null) sfxWorld = NewSource("SFX_World (auto)", 0f);
        if (tickSource == null) tickSource = NewSource("SFX_Tick (auto)", 0f);
        if (musicSource == null)
        {
            musicSource = NewSource("Music (auto)", 0f);
            musicSource.loop = true;
            musicSource.volume = 0.35f;
        }

        foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
        {
            AudioClip c = Assigned(id);
            if (c == null) c = Generated(id);
            _clips[id] = c;
        }
        if (tickClip == null) tickClip = Tone("tick", 1100f, 900f, 0.04f, 0.5f);

        RealTimeRemaining = realTimeSeconds;
        ResetAllParticles();
    }

    private void Start()
    {
        if (popups != null)
        {
            popups.StopSpawning();
            popups.ConfigureAudio(sfxUi, _clips[SfxId.PopupChime], _clips[SfxId.ErrorBuzzer],
                _clips[SfxId.UiClick], _clips[SfxId.Success]);
            popups.OnPenalty += HandlePopupPenalty;
            popups.OnTaskProgress += HandleTaskProgress;
            popups.OnAllTasksCompleted += CheckWin;
        }

        if (cameraRigAnimator != null)
        {
            cameraRigAnimator.speed = 0f;
            cameraRigAnimator.Play(0, 0, 0f);
            cameraRigAnimator.Update(0f);
        }

        ResetAllParticles();
        if (warningLight != null) warningLight.intensity = 0f;
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
        if (popups == null) return;
        popups.OnPenalty -= HandlePopupPenalty;
        popups.OnTaskProgress -= HandleTaskProgress;
        popups.OnAllTasksCompleted -= CheckWin;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        UpdateFakeTimer();
        if (State != GameState.Playing) return;

        if (_introRemaining > 0f)
        {
            _introRemaining -= Time.deltaTime;
            return;
        }

        RealTimeRemaining -= Time.deltaTime;
        if (RealTimeRemaining <= 0f)
        {
            RealTimeRemaining = 0f;
            Lose("Time ran out. The real one.");
            return;
        }

        float urgency = Difficulty01;
        if (popups != null) popups.SetDifficulty(Mathf.Lerp(0.15f, 1f, urgency));
        if (cameraFx != null) cameraFx.SetStress(urgency);

        if (!_lowTime && RealTimeRemaining <= lowTimeThreshold)
        {
            _lowTime = true;
            TriggerParticle(smoke);
            if (ui != null) ui.SetDanger(true);
        }

        _tickTimer -= Time.deltaTime;
        if (_tickTimer <= 0f)
        {
            _tickTimer = _lowTime ? 0.25f : Mathf.Lerp(1f, 0.4f, urgency);
            tickSource.pitch = Mathf.Lerp(0.9f, 1.5f, urgency);
            tickSource.PlayOneShot(tickClip, 0.6f);
        }

        if (warningLight != null)
        {
            float pulse = Mathf.Sin(Time.time * Mathf.Lerp(2f, 12f, urgency)) * 0.5f + 0.5f;
            warningLight.intensity = pulse * warningLightMax * Mathf.Lerp(0.3f, 1f, urgency);
        }
    }

    public void StartGame()
    {
        if (State != GameState.Boot) return;
        Time.timeScale = 1f;
        State = GameState.Playing;
        RealTimeRemaining = realTimeSeconds;
        _introRemaining = Mathf.Max(0f, introDuration);
        Strikes = 0;
        _lowTime = false;
        _tickTimer = 1f;

        if (cameraRigAnimator != null)
        {
            cameraRigAnimator.speed = 1f;
            cameraRigAnimator.Play(0, 0, 0f);
        }

        if (popups != null)
        {
            popups.ResetTasks();
            popups.StartSpawning(_introRemaining + 2.5f);
        }
        if (musicLoop != null)
        {
            musicSource.clip = musicLoop;
            musicSource.Play();
        }
        PlaySfx(SfxId.UiClick);
        if (ui != null) ui.OnGameStarted(_introRemaining);
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitGame()
    {
        PlaySfx(SfxId.UiClick);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void ReportModuleComplete(DefuseModule module)
    {
        if (State != GameState.Playing) return;
        _modulesDone[(int)module] = true;

        int done = 0;
        foreach (bool d in _modulesDone) if (d) done++;
        int pending = popups != null ? popups.TasksRequired - popups.TasksCompleted : 0;
        if (ui != null) ui.OnModuleCompleted(module, done, Mathf.Max(0, pending));
        CheckWin();
    }

    public void AddStrike(string reason)
    {
        if (State != GameState.Playing) return;
        Strikes++;
        RealTimeRemaining -= strikePenaltySeconds;

        bool fatal = Strikes >= maxStrikes || RealTimeRemaining <= 0f;
        if (ui != null) ui.OnStrike(Strikes, reason, fatal);

        if (fatal)
        {
            if (RealTimeRemaining < 0f) RealTimeRemaining = 0f;
            Lose(Strikes >= maxStrikes ? "Too many oopsies." : "The penalty ate your last seconds.");
            return;
        }

        PlaySfx(SfxId.ErrorBuzzer);
        PlaySparks(false);
        if (cameraFx != null) cameraFx.Shake(0.6f, 0.45f);
    }

    public void PlaySparks(bool wireCut)
    {
        ParticleSystem ps = wireCut ? sparksWire : sparksError;
        if (ps == null) ps = wireCut ? sparksError : sparksWire;
        TriggerParticle(ps);
        PlaySfx(SfxId.Spark);
    }

    public void PlaySfx(SfxId id)
    {
        if (!_clips.TryGetValue(id, out AudioClip clip) || clip == null) return;
        bool world = id == SfxId.WireSnip || id == SfxId.Spark || id == SfxId.Explosion;
        float vol = id == SfxId.UiHover ? 0.35f : 0.8f;
        (world ? sfxWorld : sfxUi).PlayOneShot(clip, vol);
    }

    public static string FormatTime(float seconds, bool centiseconds)
    {
        seconds = Mathf.Max(0f, seconds);
        int m = (int)(seconds / 60f);
        int s = (int)(seconds % 60f);
        int cs = (int)((seconds - Mathf.Floor(seconds)) * 100f);
        return centiseconds ? $"{m:00}:{s:00}.{cs:00}" : $"{m:00}:{s:00}";
    }

    [ContextMenu("Test Explosion")]
    private void DebugExplode()
    {
        if (Application.isPlaying) Lose("Test explosion");
    }

    private void ResetAllParticles()
    {
        StopAndClearParticle(sparksWire);
        StopAndClearParticle(sparksError);
        StopAndClearParticle(smoke);
        StopAndClearParticle(explosion);
        if (extraExplosions != null)
        {
            for (int i = 0; i < extraExplosions.Length; i++)
                StopAndClearParticle(extraExplosions[i]);
        }
    }

    private static void StopAndClearParticle(ParticleSystem ps)
    {
        if (ps == null) return;
        ParticleSystem[] systems = ps.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            var main = systems[i].main;
            main.playOnAwake = false;
        }
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private static void TriggerParticle(ParticleSystem ps)
    {
        if (ps == null) return;
        if (!ps.gameObject.activeInHierarchy) ps.gameObject.SetActive(true);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play(true);
    }

    private static void PauseParticle(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Pause(true);
    }

    private void UpdateFakeTimer()
    {
        float v = 60f - (_elapsed * fakeTimerSpeed) % 60f;
        if (Random.value < 0.02f) v += Random.Range(-5f, 5f);
        FakeTimeSeconds = Mathf.Clamp(v, 0f, 99f);
    }

    private void HandlePopupPenalty(string reason)
    {
        if (State != GameState.Playing) return;
        RealTimeRemaining -= popupPenaltySeconds;
        if (RealTimeRemaining <= 0f)
        {
            RealTimeRemaining = 0f;
            Lose("A pop-up finished you off.");
            return;
        }

        PlaySfx(SfxId.ErrorBuzzer);
        PlaySparks(false);
        if (cameraFx != null) cameraFx.Shake(0.3f, 0.3f);
        if (ui != null) ui.OnTimePenalty(reason);
    }

    private void HandleTaskProgress(int done, int required)
    {
        if (ui != null) ui.OnTasksProgress(done, required);
        CheckWin();
    }

    private void CheckWin()
    {
        if (State != GameState.Playing) return;
        foreach (bool d in _modulesDone) if (!d) return;
        if (popups != null && popups.TasksCompleted < popups.TasksRequired) return;
        Win();
    }

    private void Win()
    {
        State = GameState.Won;
        EndRun();
        PlaySfx(SfxId.Victory);
        if (cameraFx != null) cameraFx.SetStress(0f);
        if (ui != null) ui.ShowResult(true, "Every interface defeated. The OS is... proud?");
    }

    private void Lose(string reason)
    {
        if (State != GameState.Playing) return;
        State = GameState.Lost;
        _loseReason = reason;
        EndRun();

        TriggerParticle(explosion);
        if (extraExplosions != null)
        {
            for (int i = 0; i < extraExplosions.Length; i++)
                TriggerParticle(extraExplosions[i]);
        }

        if (scatterEnvironment)
            ScatterDebris();

        if (warningLight != null)
            StartCoroutine(ExplosionLightFlashRoutine());

        PlaySfx(SfxId.Explosion);
        if (cameraFx != null) cameraFx.Shake(0.35f, 1.2f);
        if (ui != null) ui.OnExplode();

        StartCoroutine(SnapshotSequenceRoutine());
    }

    private void ScatterDebris()
    {
        var roots = new List<Transform>();
        if (laptopRoot != null) roots.Add(laptopRoot);
        if (explodeRoots != null)
        {
            for (int i = 0; i < explodeRoots.Length; i++)
            {
                if (explodeRoots[i] != null && !roots.Contains(explodeRoots[i]))
                    roots.Add(explodeRoots[i]);
            }
        }
        if (roots.Count == 0) return;

        Vector3 blastOrigin = explosion != null
            ? explosion.transform.position
            : (laptopRoot != null ? laptopRoot.position : roots[0].position) + Vector3.down * 0.25f;

        var parts = new HashSet<Transform>();
        for (int r = 0; r < roots.Count; r++)
        {
            MeshRenderer[] renderers = roots[r].GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Transform t = renderers[i].transform;
                if (t.GetComponentInParent<Camera>() == null)
                    parts.Add(t);
            }
        }

        foreach (Transform part in parts)
        {
            part.SetParent(null, true);

            MeshCollider mc = part.GetComponent<MeshCollider>();
            if (mc != null && !mc.convex)
                mc.convex = true;

            Rigidbody rb = part.GetComponent<Rigidbody>();
            if (rb == null) rb = part.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;

            float force = debrisExplosionForce * Random.Range(0.75f, 1.35f);
            rb.AddExplosionForce(force, blastOrigin, debrisExplosionRadius, 1.6f, ForceMode.Impulse);
            rb.AddTorque(Random.onUnitSphere * force * 1.4f, ForceMode.Impulse);
        }
    }

    private IEnumerator SnapshotSequenceRoutine()
    {
        float startNorm = 1f;
        if (cameraRigAnimator != null)
        {
            startNorm = Mathf.Clamp01(cameraRigAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime);
            if (startNorm <= 0.01f) startNorm = 1f;
            cameraRigAnimator.speed = 0f;
        }

        float totalWait = Mathf.Max(0.05f, snapshotFreezeDelay);
        float pullDur = Mathf.Clamp(cameraPullbackDuration, 0.05f, totalWait);
        float elapsed = 0f;

        while (elapsed < totalWait)
        {
            elapsed += Time.unscaledDeltaTime;
            if (cameraRigAnimator != null)
            {
                float t = Mathf.Lerp(startNorm, 0f, Mathf.Clamp01(elapsed / pullDur));
                cameraRigAnimator.Play(0, 0, t);
                cameraRigAnimator.Update(0f);
            }
            yield return null;
        }

        PauseParticle(explosion);
        PauseParticle(smoke);
        PauseParticle(sparksError);
        if (extraExplosions != null)
        {
            for (int i = 0; i < extraExplosions.Length; i++)
                PauseParticle(extraExplosions[i]);
        }

        if (cameraFx != null) cameraFx.SetStress(0f);
        if (ui != null) ui.TriggerSnapshotFlash();

        Time.timeScale = 0f;

        yield return new WaitForSecondsRealtime(0.25f);
        ShowLoseScreen();
    }

    private IEnumerator ExplosionLightFlashRoutine()
    {
        warningLight.color = new Color(1f, 0.45f, 0.1f);
        float peak = Mathf.Max(warningLightMax * 3f, 20f);
        float duration = Mathf.Max(0.15f, snapshotFreezeDelay);
        float elapsed = 0f;

        while (elapsed < duration && warningLight != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            warningLight.intensity = Mathf.Lerp(peak, peak * 0.45f, t);
            yield return null;
        }
    }

    private void ShowLoseScreen()
    {
        if (ui != null) ui.ShowResult(false, _loseReason);
    }

    private void EndRun()
    {
        if (popups != null)
        {
            popups.StopSpawning();
            popups.CloseAll();
        }
        if (smoke != null && State == GameState.Won)
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (warningLight != null) warningLight.intensity = 0f;
        if (musicSource != null) musicSource.Stop();
    }

    private AudioSource NewSource(string childName, float spatialBlend)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = spatialBlend;
        return src;
    }

    private AudioClip Assigned(SfxId id)
    {
        switch (id)
        {
            case SfxId.PopupChime: return popupChime;
            case SfxId.ErrorBuzzer: return errorBuzzer;
            case SfxId.UiHover: return uiHover;
            case SfxId.UiClick: return uiClick;
            case SfxId.Dodge: return dodge;
            case SfxId.KeyPress: return keyPress;
            case SfxId.KeysShuffle: return keysShuffle;
            case SfxId.WireSnip: return wireSnip;
            case SfxId.Spark: return spark;
            case SfxId.Success: return success;
            case SfxId.Victory: return victory;
            case SfxId.Explosion: return explosionClip;
        }
        return null;
    }

    private static AudioClip Generated(SfxId id)
    {
        switch (id)
        {
            case SfxId.PopupChime: return Notes("popup_chime", new[] { 880f, 1320f }, 0.09f, 0.45f);
            case SfxId.ErrorBuzzer: return Tone("error_buzzer", 130f, 110f, 0.35f, 0.5f, 0.05f, true);
            case SfxId.UiHover: return Tone("ui_hover", 900f, 1000f, 0.04f, 0.3f);
            case SfxId.UiClick: return Tone("ui_click", 650f, 500f, 0.06f, 0.45f);
            case SfxId.Dodge: return Tone("dodge", 300f, 800f, 0.16f, 0.45f);
            case SfxId.KeyPress: return Tone("key_press", 520f, 480f, 0.05f, 0.4f);
            case SfxId.KeysShuffle: return Tone("keys_shuffle", 400f, 200f, 0.12f, 0.35f, 0.7f);
            case SfxId.WireSnip: return Tone("wire_snip", 2200f, 1200f, 0.09f, 0.55f, 0.5f);
            case SfxId.Spark: return Tone("spark", 1500f, 600f, 0.18f, 0.4f, 0.85f);
            case SfxId.Success: return Notes("success", new[] { 660f, 880f }, 0.1f, 0.45f);
            case SfxId.Victory: return Notes("victory", new[] { 523f, 659f, 784f, 1047f }, 0.16f, 0.5f);
            case SfxId.Explosion: return Tone("explosion", 90f, 30f, 1.4f, 0.9f, 0.85f);
        }
        return null;
    }

    private const int SampleRate = 44100;

    private static AudioClip Tone(string clipName, float freqStart, float freqEnd, float duration,
        float volume, float noise = 0f, bool square = false)
    {
        int n = Mathf.CeilToInt(SampleRate * duration);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            phase += 2f * Mathf.PI * Mathf.Lerp(freqStart, freqEnd, t) / SampleRate;
            float s = Mathf.Sin(phase);
            if (square) s = Mathf.Sign(s);
            s = Mathf.Lerp(s, Random.Range(-1f, 1f), noise);
            float attack = Mathf.Clamp01(i / (SampleRate * 0.004f));
            float decay = (1f - t) * (1f - t);
            data[i] = s * attack * decay * volume;
        }
        AudioClip clip = AudioClip.Create(clipName, n, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip Notes(string clipName, float[] freqs, float noteDuration, float volume)
    {
        int per = Mathf.CeilToInt(SampleRate * noteDuration);
        var data = new float[per * freqs.Length];
        for (int k = 0; k < freqs.Length; k++)
        {
            float phase = 0f;
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)per;
                phase += 2f * Mathf.PI * freqs[k] / SampleRate;
                float attack = Mathf.Clamp01(i / (SampleRate * 0.004f));
                data[k * per + i] = Mathf.Sin(phase) * attack * (1f - t * 0.7f) * volume;
            }
        }
        AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}