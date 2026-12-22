# MUD.Modules.SelectionBox.Renderer.UGUI

Thin UGUI adapter: a `RectTransform` with a fill `Image` and an outline `Image`. Screen-space overlay; world rects are projected to screen. The outline is drawn by a procedural shader (solid, dashed, dotted, rounded corners), with a 9-slice sprite only as a fallback.

![Demo](Documentation~/screenshot.png)

## Supported features

| Feature | Supported | Notes |
|---|---|---|
| `Screen` | Yes | Rect is placed in canvas space from screen pixels. |
| `WorldXZ` | Yes | Corners are projected with `worldCamera` to a screen-space bounding rect (axis-aligned; perspective trapezoids are approximated by their bounds). |
| `Fill` | Yes | Full rect. |
| `Stroke` | Yes | Inside-style border. Solid uses a 9-slice ring sprite; dashed/dotted uses a procedural outline shader. |
| `ScreenPixelStroke` / `WorldUnitStroke` | Yes | `WorldUnits` widths are converted to screen pixels with pixels-per-unit at the rect center; the border is rounded to whole pixels (1–64). |
| `Layering` | Partial | `Outline` sorting layer/order apply to the child canvas (`overlaySorting`); fill is kept behind outline in sibling order. `Fill` sorting settings are not separate. `Screen` ZOffset does not apply. |
| `NineSlice` | Yes | A supplied sprite is used for the outline; a non-zero `border` (L,B,R,T px) creates a runtime copy with that border. |
| `CornerRadius` | Yes | Rounded SDF outline and fill; a nine-slice override sprite stays square. |
| `DashedStroke` / `Dotted` | Yes | Drawn by a procedural outline shader; dash/gap lengths follow `StrokeSpace` and `DashScale`. |
| `DashShape` | Yes | `Basic` and `Rounded` caps in the procedural outline. |
| `AnimatedDash` | Yes | Advances a phase offset on the runtime outline material; `DashOffset`, `DashSpeed`, `DashDirection` and `DashTimeSource` apply. |
| `StrokeOffset` | Yes | Insets the fill edge from the stroke's inner edge. |

## Notes and limits

- Requires `targetCanvas`, `root`, `fillImage` and `outlineImage`. `worldCamera` is required for `WorldXZ` rects.
- Sorting is applied to `overlaySorting` if assigned; the shared root canvas is never modified.
- Runtime border sprites, the dashed outline material and its white sprite are cached and destroyed on `Dispose`/`OnDestroy`.
- Dashed/dotted outlines ignore `NineSlice`.
- Visibility: `Apply` sets visibility from `snapshot.IsVisible`. `SetVisible(false)` hides immediately until the next `Apply`; `SetVisible(true)` cannot show a hidden snapshot.
- For pixel-perfect fill + stroke + corner radius in one draw, use `render.shader` or `render.urpfeature`.

## Sample

`RenderUGUIDemo` toggles spaces, fill/stroke, line modes, dash controls, caps, corner radius, stroke offset and orders on an orthographic camera.
