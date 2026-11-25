using UnityEngine;
using UnityEngine.UIElements;

public class LaptopScreen : MonoBehaviour
{
    [Header("3D Laptop Screen")]
    [SerializeField] private Transform laptopScreenObject;
    [SerializeField] private BombGameManager game;
    [SerializeField] private PanelSettings panelSettings;

    [Header("Display Settings")]
    [SerializeField] private int width = 320;
    [SerializeField] private int height = 200;
    [SerializeField] private float emissionIntensity = 1.25f;

    private Texture2D _tex;
    private Color32[] _pixels;
    private float _timer;
    private int _frame;

    private static readonly Color32 BgColor = new Color32(20, 13, 38, 255);
    private static readonly Color32 HeaderIdle = new Color32(48, 195, 235, 255);
    private static readonly Color32 HeaderPlay = new Color32(61, 219, 150, 255);
    private static readonly Color32 HeaderDanger = new Color32(255, 65, 75, 255);
    private static readonly Color32 Cyan = new Color32(76, 201, 240, 255);
    private static readonly Color32 Green = new Color32(61, 219, 150, 255);
    private static readonly Color32 Amber = new Color32(255, 209, 64, 255);
    private static readonly Color32 Red = new Color32(255, 59, 69, 255);
    private static readonly Color32 DimLine = new Color32(55, 42, 92, 255);
    private static readonly Color32 DarkPanel = new Color32(31, 21, 56, 255);

    private void Awake()
    {
        if (panelSettings != null)
        {
            panelSettings.targetTexture = null;
            panelSettings.SetScreenToPanelSpaceFunction(p => p);
        }

        if (game == null)
            game = FindFirstObjectByType<BombGameManager>();

        if (laptopScreenObject == null)
            laptopScreenObject = transform;

        _tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        _pixels = new Color32[width * height];

        MeshRenderer mr = laptopScreenObject.GetComponent<MeshRenderer>();
        if (mr != null && mr.material != null)
        {
            Material mat = mr.material;
            mat.mainTexture = _tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _tex);
            if (mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", _tex);
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", Color.white * emissionIntensity);
            }
        }

        RenderTerminalFrame();
    }

    private void Update()
    {
        _timer += Time.unscaledDeltaTime;
        if (_timer < 0.07f) return;
        _timer = 0f;
        _frame++;
        RenderTerminalFrame();
    }

    private void RenderTerminalFrame()
    {
        if (_tex == null) return;

        for (int i = 0; i < _pixels.Length; i++)
            _pixels[i] = BgColor;

        GameState state = game != null ? game.State : GameState.Boot;
        bool danger = game != null && state == GameState.Playing &&
                      (game.RealTimeRemaining <= 30f || game.Strikes >= 2);

        Color32 barColor = HeaderIdle;
        if (state == GameState.Lost || danger) barColor = HeaderDanger;
        else if (state == GameState.Playing || state == GameState.Won) barColor = HeaderPlay;

        FillRect(0, height - 18, width, 18, barColor);
        FillRect(8, height - 13, 8, 8, BgColor);
        FillRect(22, height - 11, 90, 4, BgColor);

        FillRect(10, 26, 136, height - 54, DarkPanel);
        for (int row = 0; row < 11; row++)
        {
            int y = height - 42 - row * 12;
            int hash = ((row + _frame / 2) * 73) & 255;
            int len = 30 + (hash % 88);
            Color32 lineCol = (row == (_frame / 2) % 11)
                ? (danger ? Red : Cyan)
                : DimLine;
            FillRect(18, y, len, 5, lineCol);
        }

        FillRect(156, 86, 154, height - 114, DarkPanel);
        for (int x = 0; x < 142; x++)
        {
            float freq = danger ? 0.28f : (state == GameState.Playing ? 0.16f : 0.08f);
            float amp = state == GameState.Lost ? 3f : (danger ? 26f : 18f);
            int wy = 128 + Mathf.RoundToInt(Mathf.Sin((x + _frame * 4) * freq) * amp);
            Color32 waveCol = state == GameState.Lost ? Red : (danger ? Amber : Green);
            FillRect(162 + x, Mathf.Clamp(wy, 90, height - 34), 2, 3, waveCol);
        }

        FillRect(156, 26, 154, 52, DarkPanel);
        int bar1 = 30 + Mathf.RoundToInt((Mathf.Sin(_frame * 0.15f) * 0.5f + 0.5f) * 105f);
        int bar2 = 40 + Mathf.RoundToInt((Mathf.Cos(_frame * 0.11f) * 0.5f + 0.5f) * 95f);
        FillRect(164, 58, bar1, 8, danger ? Red : Cyan);
        FillRect(164, 42, bar2, 8, state == GameState.Won ? Green : Amber);

        FillRect(0, 0, width, 16, DarkPanel);
        if ((_frame / 6) % 2 == 0)
            FillRect(width - 28, 4, 20, 8, danger ? Red : Green);

        _tex.SetPixels32(_pixels);
        _tex.Apply(false);
    }

    private void FillRect(int x0, int y0, int w, int h, Color32 col)
    {
        int xMax = Mathf.Min(width, x0 + w);
        int yMax = Mathf.Min(height, y0 + h);
        x0 = Mathf.Max(0, x0);
        y0 = Mathf.Max(0, y0);

        for (int y = y0; y < yMax; y++)
        {
            int rowOffset = y * width;
            for (int x = x0; x < xMax; x++)
                _pixels[rowOffset + x] = col;
        }
    }
}