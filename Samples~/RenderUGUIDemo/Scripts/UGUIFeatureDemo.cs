using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MUD.Modules.SelectionBox;

namespace MUD.Modules.SelectionBox.Samples.RenderUGUI {
    [DisallowMultipleComponent]
    public sealed class UGUIFeatureDemo : MonoBehaviour {
        static Color Panel2=>UGUIDemoTheme.PanelSubtle; static Color TextMain=>UGUIDemoTheme.Text; static Color Accent=>UGUIDemoTheme.Accent;

        static readonly Color[] Swatches =
        {
            new Color(0.27f, 0.65f, 0.35f), new Color(0.20f, 0.70f, 1.00f), new Color(0.90f, 0.30f, 0.30f),
            new Color(0.95f, 0.75f, 0.20f), new Color(0.95f, 0.95f, 0.95f), new Color(0.10f, 0.12f, 0.14f),
        };

        [Serializable] public sealed class Row {
            public string key;
            public Button[] options;
            public Button minus, plus;
            public TMP_Text value;
            public Slider slider;
        }

        [SerializeField] MonoBehaviour rendererBehaviour;
        [SerializeField] TMP_Text stats;
        [SerializeField] Row[] rows;

        [SerializeField] SelectionBoxSpace space = SelectionBoxSpace.Screen;
        [SerializeField] float x = 420f, y = 240f, w = 520f, h = 320f;
        [SerializeField] float strokeW = 2f;
        [SerializeField] Color fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f);
        [SerializeField] Color strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
        [SerializeField] bool fillOn = true, strokeOn = true;
        [SerializeField] int fillOrder = -1, outlineOrder = 1;

        ISelectionBoxRenderer _renderer;

        float PosStep => space == SelectionBoxSpace.Screen ? 10f : 0.2f;
        float StrokeStep => space == SelectionBoxSpace.Screen ? 0.5f : 0.01f;

        void OnEnable()
        {
            _renderer = rendererBehaviour as ISelectionBoxRenderer;
            foreach (var row in rows) BindRow(row);
            Apply();
        }

        void BindRow(Row row)
        {
            switch (row.key)
            {
                case "Space":
                    row.options[0].onClick.AddListener(() => { space = SelectionBoxSpace.Screen; SetDefaultRect(); Apply(); });
                    row.options[1].onClick.AddListener(() => { space = SelectionBoxSpace.WorldXZ; SetDefaultRect(); Apply(); });
                    break;
                case "Fill":
                    row.options[0].onClick.AddListener(() => { fillOn = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { fillOn = true; Apply(); });
                    break;
                case "Stroke":
                    row.options[0].onClick.AddListener(() => { strokeOn = false; Apply(); });
                    row.options[1].onClick.AddListener(() => { strokeOn = true; Apply(); });
                    break;
                case "Preset":
                    row.options[0].onClick.AddListener(() => { ResetDefaults(); Apply(); });
                    break;
                case "FillSwatch":
                    for (int i = 0; i < row.options.Length && i < Swatches.Length; i++)
                    {
                        int v = i;
                        row.options[i].onClick.AddListener(() => { fillColor = new Color(Swatches[v].r, Swatches[v].g, Swatches[v].b, fillColor.a); Apply(); });
                    }
                    break;
                case "StrokeSwatch":
                    for (int i = 0; i < row.options.Length && i < Swatches.Length; i++)
                    {
                        int v = i;
                        row.options[i].onClick.AddListener(() => { strokeColor = new Color(Swatches[v].r, Swatches[v].g, Swatches[v].b, strokeColor.a); Apply(); });
                    }
                    break;
                case "FillA":
                    row.slider.onValueChanged.AddListener(v => { fillColor.a = v; Apply(); });
                    break;
                case "StrokeA":
                    row.slider.onValueChanged.AddListener(v => { strokeColor.a = v; Apply(); });
                    break;
                case "X": BindNumeric(row, () => x, v => x = v, PosStep); break;
                case "Y": BindNumeric(row, () => y, v => y = v, PosStep); break;
                case "W": BindNumeric(row, () => w, v => w = Mathf.Max(1f, v), PosStep); break;
                case "H": BindNumeric(row, () => h, v => h = Mathf.Max(1f, v), PosStep); break;
                case "StrokeW": BindNumeric(row, () => strokeW, v => strokeW = Mathf.Max(0.001f, v), StrokeStep); break;
                case "FillOrd": BindNumeric(row, () => fillOrder, v => fillOrder = Mathf.RoundToInt(v), 1f); break;
                case "OutOrd": BindNumeric(row, () => outlineOrder, v => outlineOrder = Mathf.RoundToInt(v), 1f); break;
            }
        }

        void BindNumeric(Row row, Func<float> get, Action<float> set, float step)
        {
            row.minus.onClick.AddListener(() => { set(get() - step); Apply(); });
            row.plus.onClick.AddListener(() => { set(get() + step); Apply(); });
        }

        void Apply()
        {
            if (_renderer != null)
            {
                var style = space == SelectionBoxSpace.Screen ? SelectionBoxStyle.DefaultScreen : SelectionBoxStyle.DefaultWorld;
                style.FillEnabled = fillOn && fillColor.a > 0.001f;
                style.FillColor = fillColor;
                style.StrokeEnabled = strokeOn && strokeColor.a > 0.001f;
                style.StrokeColor = strokeColor;
                style.StrokeWidth = strokeW;
                style.StrokeSpace = space == SelectionBoxSpace.Screen ? StrokeSpace.ScreenPixels : StrokeSpace.WorldUnits;

                _renderer.Apply(new SelectionBoxSnapshot
                {
                    Rect = new SelectionBoxRectData { Space = space, Rect = new Rect(x, y, w, h), State = SelectionBoxState.Confirmed },
                    Style = style,
                    Layering = SelectionBoxLayering.SplitByOrder(0, fillOrder, outlineOrder),
                });
            }
            UpdateStats();
        }

        void UpdateStats()
        {
            if (stats != null)
                stats.text = $"Renderer: {(_renderer != null ? _renderer.GetType().Name : "(none)")}\nSpace: {space}\nRect: {x:0.#},{y:0.#},{w:0.#},{h:0.#}\nFillOrder:{fillOrder} OutlineOrder:{outlineOrder}";

            foreach (var row in rows)
            {
                if (row.value != null)
                    row.value.text = row.key switch
                    {
                        "X" => x.ToString("0.###"), "Y" => y.ToString("0.###"),
                        "W" => w.ToString("0.###"), "H" => h.ToString("0.###"),
                        "StrokeW" => strokeW.ToString("0.###"),
                        "FillOrd" => fillOrder.ToString(), "OutOrd" => outlineOrder.ToString(),
                        _ => row.value.text,
                    };
                if (row.slider != null)
                    row.slider.SetValueWithoutNotify(row.key == "FillA" ? fillColor.a : row.key == "StrokeA" ? strokeColor.a : row.slider.value);

                if (row.options == null || row.options.Length == 0) continue;
                if (row.key is "Space" or "Fill" or "Stroke")
                {
                    int active = row.key switch
                    {
                        "Space" => (int)space, "Fill" => fillOn ? 1 : 0, _ => strokeOn ? 1 : 0,
                    };
                    for (int i = 0; i < row.options.Length; i++)
                    {
                        row.options[i].GetComponent<Image>().color = i == active ? Accent : Panel2;
                        var t = row.options[i].GetComponentInChildren<TMP_Text>();
                        if (t != null) t.color = i == active ? Color.white : TextMain;
                    }
                }
            }
        }

        void SetDefaultRect()
        {
            if (space == SelectionBoxSpace.Screen)
            { x = 420; y = 240; w = 520; h = 320; if (strokeW < 0.5f) strokeW = 2f; }
            else
            { x = -2f; y = -1.5f; w = 4f; h = 3f; if (strokeW > 1f) strokeW = 0.05f; }
        }

        void ResetDefaults()
        {
            space = SelectionBoxSpace.Screen; fillOn = true; strokeOn = true; fillOrder = -1; outlineOrder = 1;
            fillColor = new Color(0.27f, 0.65f, 0.35f, 0.12f); strokeColor = new Color(0.16f, 0.49f, 0.23f, 1f);
            SetDefaultRect();
        }
    }
}




