using UnityEngine;
using UnityEngine.UI;

namespace MUD.Modules.SelectionBox.Renderer.UGUI
{
    /// <summary>
    /// Thin UGUI adapter: a <see cref="RectTransform"/> + fill <see cref="Image"/> + outline <see cref="Image"/>.
    /// Screen-space overlay; <see cref="SelectionBoxSpace.WorldXZ"/> rects are projected to screen (bounding rect).
    /// Stroke width follows <see cref="SelectionBoxStyle.StrokeSpace"/>; the outline is drawn by a procedural
    /// shader (solid, dashed, dotted, rounded corners), with a runtime 9-slice sprite only as a fallback.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/UGUI Selection Box Renderer")]
    public sealed class UGUISelectionBoxRenderer : MonoBehaviour, ISelectionBoxRenderer, IScreenOverlayCapable, IWorldRectCapable, ISpriteLayeredCapable, INineSliceCapable, IStyleCapable, IDashAnimatedCapable
    {
        [Header("References")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private Canvas overlaySorting;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private RectTransform root;
        [SerializeField] private Image fillImage;
        [SerializeField] private Image outlineImage;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke |
            SelectionBoxFeature.ScreenPixelStroke | SelectionBoxFeature.WorldUnitStroke |
            SelectionBoxFeature.Layering | SelectionBoxFeature.NineSlice |
            SelectionBoxFeature.DashedStroke | SelectionBoxFeature.AnimatedDash |
            SelectionBoxFeature.CornerRadius | SelectionBoxFeature.DashShape | SelectionBoxFeature.StrokeOffset;

        private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
        private static readonly int StrokeWidthId = Shader.PropertyToID("_StrokeWidth");
        private static readonly int DashLengthId = Shader.PropertyToID("_DashLength");
        private static readonly int GapLengthId = Shader.PropertyToID("_GapLength");
        private static readonly int DashOffsetId = Shader.PropertyToID("_DashOffset");
        private static readonly int LineModeId = Shader.PropertyToID("_LineMode");
        private static readonly int CornerRadiusId = Shader.PropertyToID("_CornerRadius");
        private static readonly int DashShapeId = Shader.PropertyToID("_DashShape");

        private SelectionBoxSnapshot _snapshot;
        private bool _visible;
        private Sprite _runtimeBorderSprite;
        private readonly System.Collections.Generic.Dictionary<int, Sprite> _borderCache = new System.Collections.Generic.Dictionary<int, Sprite>();
        private readonly System.Collections.Generic.List<Object> _borderAssets = new System.Collections.Generic.List<Object>();
        private Sprite _nineSliceSprite;
        private Vector4 _nineSliceBorder;
        private Sprite _ownedNineSliceSprite;
        private Sprite _ownedNineSliceSource;
        private Vector4 _ownedNineSliceBorder;
        private float _worldY = 0f;
        private float _animOffset;
        private Vector2 _rectSize;
        private Material _baseOutlineMaterial;
        private Sprite _baseOutlineSprite;
        private Image.Type _baseOutlineType = Image.Type.Simple;
        private bool _baseCaptured;
        private bool _sortingApplied;
        private bool _outlineStretched;
        private float _fillInset = float.NaN;
        private Material _baseFillMaterial;
        private Sprite _baseFillSprite;
        private Image.Type _baseFillType = Image.Type.Simple;
        private Material _fillMaterial;
        private Material _dashMaterial;
        private Texture2D _whiteTex;
        private Sprite _whiteSprite;

        private bool IsCurrentlyVisible => _visible && _snapshot.IsVisible;

        public bool IsSupported => targetCanvas != null && root != null && fillImage != null && outlineImage != null;
        public bool IsVisible => IsCurrentlyVisible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        private void OnEnable()
        {
            if (IsCurrentlyVisible && IsSupported)
            {
                ApplyVisibility();
                ApplyRect();
                ApplyVisuals();
                SetLayering(_snapshot.Layering);
            }
        }

        private void OnDisable() => Cleanup();
        private void OnDestroy() => Cleanup();

        private void Update()
        {
            if (!IsCurrentlyVisible || !IsSupported) return;
            if (_snapshot.Style.LineMode == SelectionBoxLineMode.Solid) return;
            SelectionBoxRenderMath.AdvanceDash(ref _animOffset, _snapshot.Style);
        }

        private void LateUpdate()
        {
            if (!IsCurrentlyVisible || !IsSupported) return;
            ApplyVisibility();
            ApplyRect();
            ApplyVisuals();
        }

        public void SetDashAnimation(bool enabled, float speed, float direction, DashTimeSource timeSource)
        {
            var s = _snapshot.Style;
            s.DashAnimated = enabled; s.DashSpeed = speed;
            s.DashDirection = direction == 0f ? 1f : direction; s.DashTimeSource = timeSource;
            _snapshot.Style = s;
            if (IsCurrentlyVisible && IsSupported) ApplyVisuals();
        }

        public void ConfigureScreenOverlay(Canvas canvas) { targetCanvas = canvas; }
        public void ConfigureWorld(Camera camera, float worldY = 0f) { worldCamera = camera; _worldY = worldY; }

        public void SetLayering(SelectionBoxLayering layering)
        {
            // isolate ordering on a dedicated child canvas; never touch the shared root canvas
            if (overlaySorting != null
                && (!_sortingApplied
                    || overlaySorting.sortingLayerID != layering.Outline.SortingLayerId
                    || overlaySorting.sortingOrder != layering.Outline.SortingOrder))
            {
                overlaySorting.overrideSorting = true;
                overlaySorting.sortingLayerID = layering.Outline.SortingLayerId;
                overlaySorting.sortingOrder = layering.Outline.SortingOrder;
                _sortingApplied = true;
            }
            // fill behind outline within our own root
            if (fillImage != null && fillImage.transform.GetSiblingIndex() != 0) fillImage.transform.SetSiblingIndex(0);
            if (outlineImage != null && outlineImage.transform.GetSiblingIndex() != outlineImage.transform.parent.childCount - 1)
                outlineImage.transform.SetAsLastSibling();
        }

        public void SetNineSlice(Sprite sprite, Vector4 border)
        {
            _nineSliceSprite = sprite;
            _nineSliceBorder = border;
            if (IsCurrentlyVisible) ApplyVisuals();
        }

        public void SetStyle(SelectionBoxStyle style)
        {
            _snapshot.Style = style;
            if (IsCurrentlyVisible && IsSupported) ApplyVisuals();
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            ApplyVisibility();
            if (IsCurrentlyVisible && IsSupported)
            {
                ApplyRect();
                ApplyVisuals();
            }
        }

        public void Apply(in SelectionBoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            ApplyVisibility();
            if (!IsCurrentlyVisible || !IsSupported) return;
            ApplyRect();
            ApplyVisuals();
            SetLayering(snapshot.Layering);
        }

        public void Dispose()
        {
            _visible = false;
            Cleanup();
        }

        private void Cleanup()
        {
            if (fillImage != null)
            {
                fillImage.enabled = false;
                if (_baseCaptured)
                {
                    fillImage.material = _baseFillMaterial;
                    fillImage.sprite = _baseFillSprite;
                    fillImage.type = _baseFillType;
                }
            }
            if (outlineImage != null)
            {
                outlineImage.enabled = false;
                if (_baseCaptured)
                {
                    outlineImage.sprite = _baseOutlineSprite;
                    outlineImage.material = _baseOutlineMaterial;
                    outlineImage.type = _baseOutlineType;
                }
            }
            if (root != null) root.gameObject.SetActive(false);
            DestroyRuntimeAssets();
        }

        private void ApplyVisibility()
        {
            if (root != null) root.gameObject.SetActive(IsCurrentlyVisible && IsSupported);
        }

        private void ApplyRect()
        {
            var canvas = targetCanvas;
            var canvasRect = (RectTransform)canvas.transform;
            var rect = _snapshot.Rect.Rect;

            Rect screenRect;
            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                var cam = worldCamera;
                if (cam == null)
                {
                    _rectSize = Vector2.zero;
                    if (root != null) root.gameObject.SetActive(false);
                    return;
                }
                Vector3 c0 = cam.WorldToScreenPoint(new Vector3(rect.xMin, _worldY, rect.yMin));
                Vector3 c1 = cam.WorldToScreenPoint(new Vector3(rect.xMin, _worldY, rect.yMax));
                Vector3 c2 = cam.WorldToScreenPoint(new Vector3(rect.xMax, _worldY, rect.yMin));
                Vector3 c3 = cam.WorldToScreenPoint(new Vector3(rect.xMax, _worldY, rect.yMax));
                float minX = Mathf.Min(Mathf.Min(c0.x, c1.x), Mathf.Min(c2.x, c3.x));
                float maxX = Mathf.Max(Mathf.Max(c0.x, c1.x), Mathf.Max(c2.x, c3.x));
                float minY = Mathf.Min(Mathf.Min(c0.y, c1.y), Mathf.Min(c2.y, c3.y));
                float maxY = Mathf.Max(Mathf.Max(c0.y, c1.y), Mathf.Max(c2.y, c3.y));
                screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            }
            else
            {
                screenRect = rect;
            }

            Vector2 localMin, localMax = default;
            bool converted;
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                // Overlay canvas world space is screen pixels; invert the canvas transform so a CanvasScaler
                // scale factor is applied exactly once (local units = screen pixels / scaleFactor).
                Vector3 a = canvasRect.InverseTransformPoint(new Vector3(screenRect.xMin, screenRect.yMin, 0f));
                Vector3 b = canvasRect.InverseTransformPoint(new Vector3(screenRect.xMax, screenRect.yMax, 0f));
                localMin = new Vector2(a.x, a.y);
                localMax = new Vector2(b.x, b.y);
                converted = true;
            }
            else
            {
                converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screenRect.xMin, screenRect.yMin), canvas.worldCamera, out localMin) &&
                            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screenRect.xMax, screenRect.yMax), canvas.worldCamera, out localMax);
            }
            if (converted)
            {
                var min = Vector2.Min(localMin, localMax);
                var max = Vector2.Max(localMin, localMax);
                var size = max - min;
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
                root.pivot = new Vector2(0.5f, 0.5f);
                root.anchoredPosition = (min + max) * 0.5f;
                root.sizeDelta = new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y));
                _rectSize = root.sizeDelta;
            }
        }

        private void ApplyVisuals()
        {
            if (!_baseCaptured)
            {
                _baseCaptured = true;
                if (fillImage != null)
                {
                    _baseFillMaterial = fillImage.material;
                    _baseFillSprite = fillImage.sprite;
                    _baseFillType = fillImage.type;
                }
                if (outlineImage != null)
                {
                    _baseOutlineSprite = outlineImage.sprite;
                    _baseOutlineMaterial = outlineImage.material;
                    _baseOutlineType = outlineImage.type;
                }
            }
            var style = _snapshot.Style;
            float opacity = SelectionBoxRenderMath.ResolveOpacity(style);
            float ppu = ResolvePpu();

            var fill = SelectionBoxRenderMath.WithOpacity(style.FillColor, opacity);
            var stroke = SelectionBoxRenderMath.WithOpacity(style.StrokeColor, opacity);
            float strokePx = ResolveStrokePixels(style);
            float offsetPx = style.StrokeSpace == StrokeSpace.ScreenPixels ? style.StrokeOffset : style.StrokeOffset * ppu;
            bool strokeVisible = style.StrokeEnabled && stroke.a > 0.001f && strokePx > 0.001f;

            float invScale = 1f / CanvasScale;
            float cornerLocal = Mathf.Max(0f, ResolveCornerRadiusPixels(style, ppu)) * invScale;
            float fillInset = strokeVisible ? Mathf.Max(0f, strokePx + offsetPx) * invScale : 0f;

            ApplyFill(fill, fillInset, Mathf.Max(0f, cornerLocal - fillInset));

            outlineImage.color = stroke;
            outlineImage.enabled = strokeVisible;
            if (!_outlineStretched) { Stretch(outlineImage.rectTransform, 0f); _outlineStretched = true; }
            if (outlineImage.transform.GetSiblingIndex() != outlineImage.transform.parent.childCount - 1)
                outlineImage.transform.SetAsLastSibling();
            if (!strokeVisible) return;

            if (_nineSliceSprite != null)
            {
                outlineImage.material = _baseOutlineMaterial;
                outlineImage.sprite = BuildNineSliceSprite();
                outlineImage.type = Image.Type.Sliced;
                return;
            }

            var outlineMaterial = EnsureDashMaterial();
            if (outlineMaterial == null)
            {
                // shortcut: border sprite capped at 64 px; raise if thicker strokes are needed.
                int px = Mathf.Clamp(Mathf.RoundToInt(strokePx / CanvasScale), 1, 64);
                EnsureRuntimeBorderSprite(px);
                outlineImage.material = _baseOutlineMaterial;
                outlineImage.sprite = _runtimeBorderSprite;
                outlineImage.type = Image.Type.Sliced;
                return;
            }

            EnsureWhiteSprite();
            outlineImage.sprite = _whiteSprite;
            outlineImage.type = Image.Type.Simple;
            outlineImage.material = outlineMaterial;
            ApplyOutlineParams(outlineMaterial, style, strokePx, cornerLocal, ppu, invScale);
        }

        private void ApplyFill(Color fill, float inset, float corner)
        {
            if (fillImage == null) return;
            fillImage.color = fill;
            fillImage.enabled = _snapshot.Style.FillEnabled && fill.a > 0.001f;
            if (!_fillInset.Equals(inset)) { Stretch(fillImage.rectTransform, inset); _fillInset = inset; }
            if (fillImage.transform.GetSiblingIndex() != 0) fillImage.transform.SetSiblingIndex(0);
            if (!fillImage.enabled) return;

            var outlineMaterial = EnsureDashMaterial();
            if (corner <= 0.0001f || outlineMaterial == null)
            {
                fillImage.material = _baseFillMaterial;
                fillImage.sprite = _baseFillSprite;
                fillImage.type = _baseFillType;
                return;
            }

            if (_fillMaterial == null)
            {
                _fillMaterial = new Material(outlineMaterial)
                {
                    name = "SelectionBoxUGUIFill (Instance)",
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }
            fillImage.material = _fillMaterial;
            // The outline math needs linear UVs, so the fill uses the same 1x1 white quad as the stroke.
            EnsureWhiteSprite();
            fillImage.sprite = _whiteSprite;
            fillImage.type = Image.Type.Simple;

            float w = Mathf.Max(0.0001f, _rectSize.x - inset * 2f);
            float h = Mathf.Max(0.0001f, _rectSize.y - inset * 2f);
            _fillMaterial.SetVector(RectSizeId, new Vector4(w, h, 0f, 0f));
            // A stroke at least as wide as the rect turns the ring into a solid rounded rect.
            _fillMaterial.SetFloat(StrokeWidthId, Mathf.Max(w, h));
            _fillMaterial.SetFloat(CornerRadiusId, corner);
            _fillMaterial.SetFloat(LineModeId, 0f);
            _fillMaterial.SetFloat(DashLengthId, 1f);
            _fillMaterial.SetFloat(GapLengthId, 1f);
            _fillMaterial.SetFloat(DashOffsetId, 0f);
            _fillMaterial.SetFloat(DashShapeId, 0f);
        }

        private float ResolveCornerRadiusPixels(in SelectionBoxStyle style, float ppu)
        {
            float corner = Mathf.Max(0f, style.CornerRadius);
            return _snapshot.Rect.Space == SelectionBoxSpace.WorldXZ ? corner * ppu : corner;
        }

        private float CanvasScale => targetCanvas != null ? Mathf.Max(0.0001f, targetCanvas.scaleFactor) : 1f;

        private float ResolveStrokePixels(in SelectionBoxStyle style)
        {
            if (style.StrokeWidth <= 0f) return 0f;
            if (style.StrokeSpace == StrokeSpace.ScreenPixels) return style.StrokeWidth;
            return style.StrokeWidth * ResolvePpu();
        }

        private float ResolvePpu()
        {
            float ppu = 1f;
            var rect = _snapshot.Rect.Rect;
            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                if (worldCamera != null)
                    ppu = SelectionBoxRenderMath.PixelsPerUnitOnXZ(worldCamera, new Vector3(rect.center.x, _worldY, rect.center.y));
            }
            else
            {
                var cam = worldCamera != null ? worldCamera : (targetCanvas != null ? targetCanvas.worldCamera : null);
                if (cam != null)
                {
                    const float dist = 10f;
                    var centerWorld = cam.ScreenToWorldPoint(new Vector3(rect.center.x, rect.center.y, dist));
                    ppu = SelectionBoxRenderMath.PixelsPerUnitFacingCamera(cam, centerWorld, dist);
                }
            }
            return ppu;
        }

        private void ApplyOutlineParams(Material mat, in SelectionBoxStyle style, float strokePx, float cornerLocal, float ppu, float invScale)
        {
            float scale = Mathf.Max(0.0001f, style.DashScale);
            float dash, gap;
            if (style.LineMode == SelectionBoxLineMode.Dotted)
            {
                dash = strokePx;
                gap = strokePx * 1.5f;
            }
            else
            {
                dash = SelectionBoxRenderMath.LengthToPixels(style.DashLength, style.StrokeSpace, ppu);
                gap = SelectionBoxRenderMath.LengthToPixels(style.GapLength, style.StrokeSpace, ppu);
            }
            dash = Mathf.Max(0.0001f, dash * scale * invScale);
            gap = Mathf.Max(0.0001f, gap * scale * invScale);
            float offset = SelectionBoxRenderMath.LengthToPixels(_animOffset + style.DashOffset, style.StrokeSpace, ppu) * invScale;

            mat.SetVector(RectSizeId, new Vector4(Mathf.Max(0.0001f, _rectSize.x), Mathf.Max(0.0001f, _rectSize.y), 0f, 0f));
            mat.SetFloat(StrokeWidthId, Mathf.Max(0.0001f, strokePx * invScale));
            mat.SetFloat(DashLengthId, dash);
            mat.SetFloat(GapLengthId, gap);
            mat.SetFloat(DashOffsetId, offset);
            mat.SetFloat(LineModeId, style.LineMode == SelectionBoxLineMode.Dotted ? 2f : style.LineMode == SelectionBoxLineMode.Solid ? 0f : 1f);
            mat.SetFloat(CornerRadiusId, cornerLocal);
            mat.SetFloat(DashShapeId, (float)style.DashShape);
        }

        private Material EnsureDashMaterial()
        {
            if (_dashMaterial != null) return _dashMaterial;
            Material source = Resources.Load<Material>("SelectionBoxUGUIOutline");
            Shader shader = source != null ? source.shader : Shader.Find("MUD/SelectionBox/UGUIOutline");
            if (shader == null) return null;
            _dashMaterial = new Material(shader)
            {
                name = "SelectionBoxUGUIOutline (Instance)",
                hideFlags = HideFlags.HideAndDontSave,
            };
            return _dashMaterial;
        }

        private void EnsureWhiteSprite()
        {
            if (_whiteSprite != null) return;
            _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
            _whiteSprite = Sprite.Create(_whiteTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
            _whiteSprite.name = "SelectionBoxUGUIWhite";
            _whiteSprite.hideFlags = HideFlags.HideAndDontSave;
        }

        private Sprite BuildNineSliceSprite()
        {
            if (_nineSliceBorder == Vector4.zero) return _nineSliceSprite;
            if (_ownedNineSliceSprite != null && _ownedNineSliceSource == _nineSliceSprite && _ownedNineSliceBorder == _nineSliceBorder)
                return _ownedNineSliceSprite;
            DestroyAsset(_ownedNineSliceSprite);
            _ownedNineSliceSprite = Sprite.Create(_nineSliceSprite.texture, _nineSliceSprite.textureRect, new Vector2(0.5f, 0.5f),
                _nineSliceSprite.pixelsPerUnit, 0, SpriteMeshType.FullRect, _nineSliceBorder);
            _ownedNineSliceSprite.name = "SelectionBoxUGUINineSlice";
            _ownedNineSliceSource = _nineSliceSprite;
            _ownedNineSliceBorder = _nineSliceBorder;
            return _ownedNineSliceSprite;
        }

        private void EnsureRuntimeBorderSprite(int borderPx)
        {
            borderPx = Mathf.Clamp(borderPx, 1, 64);
            // Cache by pixel size: a zooming camera or animated width would otherwise rebuild every frame.
            if (_borderCache.TryGetValue(borderPx, out var cached) && cached != null)
            {
                _runtimeBorderSprite = cached;
                return;
            }

            int size = borderPx * 2 + 1;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool border = x < borderPx || x >= size - borderPx || y < borderPx || y >= size - borderPx;
                    tex.SetPixel(x, y, border ? Color.white : Color.clear);
                }
            tex.Apply();

            float refPpu = targetCanvas != null && targetCanvas.referencePixelsPerUnit > 0f ? targetCanvas.referencePixelsPerUnit : 100f;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), refPpu, 0,
                SpriteMeshType.FullRect, new Vector4(borderPx, borderPx, borderPx, borderPx));
            sprite.name = "SelectionBoxUGUIBorder";
            _borderCache[borderPx] = sprite;
            _borderAssets.Add(tex);
            _borderAssets.Add(sprite);
            _runtimeBorderSprite = sprite;
        }

        private static void DestroyAsset(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void DestroyRuntimeAssets()
        {
            foreach (var asset in _borderAssets) DestroyAsset(asset);
            _borderAssets.Clear();
            _borderCache.Clear();
            DestroyAsset(_ownedNineSliceSprite);
            _ownedNineSliceSource = null;
            _ownedNineSliceBorder = default;
            DestroyAsset(_fillMaterial);
            DestroyAsset(_dashMaterial);
            DestroyAsset(_whiteSprite);
            DestroyAsset(_whiteTex);
            _runtimeBorderSprite = null;
            _ownedNineSliceSprite = null;
            _fillMaterial = null;
            _dashMaterial = null;
            _whiteSprite = null;
            _whiteTex = null;
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
