# MUD.Modules.Box.Renderer.UGUI

Thin UGUI adapter for `IBoxRenderer` / `BoxSnapshot`: a `RectTransform` with a fill `Image` and an outline `Image`. Screen-space overlay; world rects are projected to screen. The outline is drawn by a procedural shader (solid, dashed, dotted, rounded corners), with a 9-slice sprite only as a fallback.

![UGUI Renderer Demo](Documentation~/screenshot.png)

## Requirements

- Unity **2022.3 LTS** or newer.
- [`com.mud.modules.box.core`](https://github.com/MUDV587/com.mud.modules.box.core) 0.2.0
- Unity UGUI (`com.unity.ugui`)

## Installation

### Package Manager (Git URL)

1. Open **Window > Package Manager**.
2. Click **+**.
3. Choose **Add package from git URL...**.
4. Enter:

```text
https://github.com/MUDV587/com.mud.modules.box.renderer.ugui.git#v0.1.1
```

### manifest.json

Add this entry to `Packages/manifest.json`:

```json
"com.mud.modules.box.renderer.ugui": "https://github.com/MUDV587/com.mud.modules.box.renderer.ugui.git#v0.1.1"
```

## Usage

Add `UGUIBoxRenderer` to a GameObject, assign `root` (`RectTransform`), `fillImage` and `outlineImage`, and either assign `targetCanvas` or place `root` under a `Canvas` so the canvas is resolved from the parent hierarchy:

```csharp
using MUD.Modules.Box.Renderer.UGUI;
using MUD.Modules.SelectionBox;

var renderer = gameObject.AddComponent<UGUIBoxRenderer>();
driver.SetRenderer(renderer); // SelectionBoxDriver from com.mud.modules.selectionbox.core
```

Assign `worldCamera` for `WorldXZ` rects and `overlaySorting` (optional child `Canvas`) for independent outline sorting.

## Supported features

| Feature | Supported | Notes |
|---|---|---|
| `Screen` | Yes | Rect is placed in canvas space from screen pixels. |
| `WorldXZ` | Yes | Corners are projected with `worldCamera` to a screen-space bounding rect (axis-aligned; perspective trapezoids are approximated by their bounds). |
| `Fill` | Yes | Full rect. |
| `Stroke` | Yes | Inside-style border. Drawn by a procedural outline shader (solid, dashed, dotted, rounded corners); a 9-slice ring sprite is used only when the shader is unavailable. |
| `ScreenPixelStroke` / `WorldUnitStroke` | Yes | `WorldUnits` widths are converted to screen pixels with pixels-per-unit at the rect center; the border is rounded to whole pixels (1–64). |
| `Layering` | Partial | `Outline` sorting layer/order apply to the child canvas (`overlaySorting`); fill is kept behind outline in sibling order. `Fill` sorting settings are not separate. `Screen` ZOffset does not apply. |
| `NineSlice` | Yes | A supplied sprite is used for the outline; a non-zero `border` (L,B,R,T px) creates a runtime copy with that border. |
| `CornerRadius` | Yes | Rounded SDF outline and fill; a nine-slice override sprite stays square. |
| `DashedStroke` / `Dotted` | Yes | Drawn by a procedural outline shader; dash/gap lengths follow `StrokeSpace` and `DashScale`. |
| `DashShape` | Yes | `Basic` and `Rounded` caps in the procedural outline. |
| `AnimatedDash` | Yes | Advances a phase offset on the runtime outline material; `DashOffset`, `DashSpeed`, `DashDirection` and `DashTimeSource` apply. |
| `StrokeOffset` | Yes | Insets the fill edge from the stroke's inner edge. |

## Notes and limits

- Requires `root`, `fillImage` and `outlineImage`, plus a `Canvas` (`targetCanvas`, or resolved from `root`'s parent hierarchy when left empty). `worldCamera` is required for `WorldXZ` rects.
- Sorting is applied to `overlaySorting` if assigned; the shared root canvas is never modified.
- Runtime border sprites, the dashed outline material and its white sprite are cached and destroyed on `Dispose`/`OnDestroy`.
- Dashed/dotted outlines ignore `NineSlice`; the nine-slice override only applies to `Solid`.
- Visibility: `Apply` sets visibility from `snapshot.IsVisible`. `SetVisible(false)` hides immediately until the next `Apply`; `SetVisible(true)` cannot show a hidden snapshot. Hidden boxes deactivate `root`'s GameObject.
- For pixel-perfect fill + stroke + corner radius in one draw, use `render.shader` or `render.rendererfeature`.

## Sample

`RenderUGUIDemo` (in `Samples~/RenderUGUIDemo`) is a renderer-only demo: hidden by default, left-drag creates up to eight recycled boxes, and the panel toggles `Space`, fill/stroke, colors, line modes, dash controls, caps, corner radius, stroke offset and orders on an orthographic camera.

## License

MIT. See [LICENSE](./LICENSE).
