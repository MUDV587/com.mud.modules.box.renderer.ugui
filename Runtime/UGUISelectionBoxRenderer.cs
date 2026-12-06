using UnityEngine;
using UnityEngine.UI;

namespace MUD.Modules.SelectionBox.Render.UGUI
{
    /// <summary>
    /// Thin UGUI adapter: a <see cref="RectTransform"/> + fill <see cref="Image"/> + outline <see cref="Image"/> (9-sliced border).
    /// Screen-space overlay; <see cref="SelectionBoxSpace.WorldXZ"/> rects are projected to screen. No world rendering.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/UGUI Selection Box Renderer")]
    public sealed class UGUISelectionBoxRenderer : MonoBehaviour, ISelectionBoxRenderer, IScreenOverlayCapable, IWorldRectCapable, ISpriteLayeredCapable, INineSliceCapable, IStyleCapable
    {
        [Header("References")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private RectTransform root;
        [SerializeField] private Image fillImage;
        [SerializeField] private Image outlineImage;
        [SerializeField] private bool createChildrenIfMissing = true;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke | 
                       SelectionBoxFeature.Layering | SelectionBoxFeature.NineSlice;

        private SelectionBoxSnapshot _snapshot;
        private bool _visible;
        private Sprite _runtimeBorderSprite;
        private Texture2D _runtimeBorderTex;
        private int _runtimeBorderPx = -1;
        private Sprite _nineSliceSprite;
        private Vector4 _nineSliceBorder;
        private Canvas _overlaySorting;   // dedicated child canvas to isolate ordering
        private float _worldY = 0f;

        public bool IsSupported => targetCanvas != null || GetComponentInParent<Canvas>() != null;
        public bool IsVisible => _visible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        private void Awake() { EnsureSetup(); ApplyVisibility(); }

        private void OnDestroy()
        {
            if (_runtimeBorderSprite != null) Destroy(_runtimeBorderSprite);
            if (_runtimeBorderTex != null) Destroy(_runtimeBorderTex);
        }

        public void ConfigureScreenOverlay(Canvas canvas) { targetCanvas = canvas; }
        public void ConfigureWorld(Camera camera, float worldY = 0f) { worldCamera = camera; _worldY = worldY; }

        public void SetLayering(SelectionBoxLayering layering)
        {
            // isolate ordering on a dedicated child canvas; never touch the shared root canvas
            EnsureOverlayCanvas();
            if (_overlaySorting != null)
            {
                _overlaySorting.overrideSorting = true;
                _overlaySorting.sortingOrder = layering.Outline.SortingOrder;
            }
            // fill behind outline within our own root
            if (fillImage != null) fillImage.transform.SetSiblingIndex(0);
            if (outlineImage != null) outlineImage.transform.SetAsLastSibling();
        }

        public void SetNineSlice(Sprite sprite, Vector4 border)
        {
            _nineSliceSprite = sprite;
            _nineSliceBorder = border;
            EnsureSetup();
            if (outlineImage != null)
            {
                outlineImage.sprite = sprite != null ? sprite : _runtimeBorderSprite;
                outlineImage.type = Image.Type.Sliced;
            }
        }

        public void SetStyle(SelectionBoxStyle style) { _snapshot.Style = style; ApplyVisuals(); }
        public void SetVisible(bool visible) { _visible = visible; ApplyVisibility(); }

        public void Apply(in SelectionBoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            EnsureSetup();
            ApplyVisibility();
            if (!_visible) return;
            ApplyRect();
            ApplyVisuals();
            SetLayering(snapshot.Layering);
        }

        public void Dispose()
        {
            if (_runtimeBorderSprite != null) Destroy(_runtimeBorderSprite);
            if (_runtimeBorderTex != null) Destroy(_runtimeBorderTex);
            if (this != null) Destroy(gameObject);
        }

        private void EnsureSetup()
        {
            if (targetCanvas == null) targetCanvas = GetComponentInParent<Canvas>();
            if (targetCanvas == null) targetCanvas = FindObjectOfType<Canvas>();

            if (root == null)
            {
                var go = new GameObject("SelectionBoxUGUIRoot", typeof(RectTransform));
                go.transform.SetParent(targetCanvas != null ? targetCanvas.transform : transform, false);
                root = go.GetComponent<RectTransform>();
                root.anchorMin = new Vector2(0.5f, 0.5f); root.anchorMax = new Vector2(0.5f, 0.5f); root.pivot = new Vector2(0.5f, 0.5f);
            }

            if (createChildrenIfMissing)
            {
                if (fillImage == null) fillImage = CreateImage("Fill", new Color(0.2f, 0.7f, 1f, 0.12f));
                if (outlineImage == null) outlineImage = CreateImage("Outline", new Color(0.2f, 0.7f, 1f, 1f));
            }

            if (fillImage != null) fillImage.transform.SetSiblingIndex(0);
            if (outlineImage != null) outlineImage.transform.SetAsLastSibling();
        }

        private void EnsureOverlayCanvas()
        {
            if (_overlaySorting != null || root == null) return;
            _overlaySorting = root.gameObject.GetComponent<Canvas>();
            if (_overlaySorting == null) _overlaySorting = root.gameObject.AddComponent<Canvas>();
        }

        private Image CreateImage(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color; img.raycastTarget = false; img.type = Image.Type.Simple;
            return img;
        }

        private void ApplyVisibility()
        {
            if (root != null) root.gameObject.SetActive(_visible);
        }

        private void ApplyRect()
        {
            if (root == null) return;
            var canvas = targetCanvas != null ? targetCanvas : GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var canvasRect = canvas.transform as RectTransform;
            if (canvasRect == null) return;

            Rect screenRect;
            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                var cam = worldCamera != null ? worldCamera : Camera.main;
                if (cam == null) return;
                var r = _snapshot.Rect.Rect;
                Vector3 c0 = cam.WorldToScreenPoint(new Vector3(r.xMin, _worldY, r.yMin));
                Vector3 c1 = cam.WorldToScreenPoint(new Vector3(r.xMax, _worldY, r.yMax));
                screenRect = Rect.MinMaxRect(Mathf.Min(c0.x, c1.x), Mathf.Min(c0.y, c1.y), Mathf.Max(c0.x, c1.x), Mathf.Max(c0.y, c1.y));
            }
            else
            {
                screenRect = _snapshot.Rect.Rect;
            }

            Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screenRect.xMin, screenRect.yMin), uiCam, out var localMin) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screenRect.xMax, screenRect.yMax), uiCam, out var localMax))
            {
                var min = Vector2.Min(localMin, localMax);
                var max = Vector2.Max(localMin, localMax);
                var size = max - min;
                root.anchoredPosition = (min + max) * 0.5f;
                root.sizeDelta = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
            }
        }

        private void ApplyVisuals()
        {
            var style = _snapshot.Style;
            float opacity = SelectionBoxRenderMath.ResolveOpacity(style);

            if (fillImage != null)
            {
                fillImage.color = SelectionBoxRenderMath.WithOpacity(style.FillColor, opacity);
                fillImage.enabled = style.FillEnabled;
                Stretch(fillImage.rectTransform, 0f);
                fillImage.transform.SetSiblingIndex(0);
            }

            if (outlineImage != null)
            {
                var c = SelectionBoxRenderMath.WithOpacity(style.StrokeColor, opacity);
                outlineImage.color = c;
                outlineImage.enabled = style.StrokeEnabled && c.a > 0.001f;
                Stretch(outlineImage.rectTransform, 0f);
                outlineImage.transform.SetAsLastSibling();

                if (_nineSliceSprite != null)
                {
                    outlineImage.sprite = _nineSliceSprite;
                    outlineImage.type = Image.Type.Sliced;
                }
                else if (outlineImage.sprite == null || outlineImage.sprite == _runtimeBorderSprite)
                {
                    int px = Mathf.Clamp(Mathf.RoundToInt(style.StrokeWidth <= 0f ? 1f : style.StrokeWidth), 1, 64);
                    EnsureRuntimeBorderSprite(px);
                    outlineImage.sprite = _runtimeBorderSprite;
                    outlineImage.type = Image.Type.Sliced;
                }
                // hide outline for non-solid line modes honestly
                if (style.LineMode != SelectionBoxLineMode.Solid) { /* dashed not supported by uGUI border; see Supports */ }
            }
        }


        private void EnsureRuntimeBorderSprite(int borderPx)
        {
            borderPx = Mathf.Clamp(borderPx, 1, 64);
            if (_runtimeBorderSprite != null && _runtimeBorderPx == borderPx) return;
            _runtimeBorderPx = borderPx;

            if (_runtimeBorderSprite != null) Destroy(_runtimeBorderSprite);
            if (_runtimeBorderTex != null) Destroy(_runtimeBorderTex);

            int size = borderPx * 2 + 1;
            _runtimeBorderTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool border = x < borderPx || x >= size - borderPx || y < borderPx || y >= size - borderPx;
                    _runtimeBorderTex.SetPixel(x, y, border ? Color.white : Color.clear);
                }
            _runtimeBorderTex.Apply();

            Vector4 spriteBorder = _nineSliceSprite != null ? _nineSliceBorder : new Vector4(borderPx, borderPx, borderPx, borderPx);
            _runtimeBorderSprite = Sprite.Create(_runtimeBorderTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, spriteBorder);
            _runtimeBorderSprite.name = "SelectionBoxUGUIBorder";
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}




