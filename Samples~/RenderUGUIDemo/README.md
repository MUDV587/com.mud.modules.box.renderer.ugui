# UGUI Renderer Demo

## 场景元信息

| 项 | 内容 |
|----|------|
| 场景名称 | UGUI Renderer Demo |
| 路径 | `Assets/Samples/MUD.Modules.Box.Renderer.UGUI/0.1.0/MUD.Modules.Box.Renderer.UGUI Demo/Scenes/UGUIDemo.unity` |
| 包内镜像 | `Packages/com.mud.modules.box.renderer.ugui/Samples~/RenderUGUIDemo` |
| 目标 / 展示内容 | 使用 UGUI 后端渲染 SelectionBox：默认不显示，拖拽创建最多 8 个并循环复用槽位；面板调整渲染参数 |
| 负责人 | 示例场景（未指定） |
| 关联需求/任务 | Box Renderer 示例场景 |
| 依赖项 | `com.mud.modules.box.renderer.ugui`、`com.mud.modules.selectionbox.core`、`com.mud.modules.box.core`、TextMeshPro、URP |
| 起始模板/基线 | 无（场景层级遵循 `docs/SceneCreationSpec.md`） |
| 确定性输入 | 无随机；固定 8 个锚点 `Anchor_0..7` + 1 个实时预览 `SelectionBoxLive` |

## 如何打开与运行

1. 在 Unity 中打开 `Assets/Samples/MUD.Modules.Box.Renderer.UGUI/0.1.0/MUD.Modules.Box.Renderer.UGUI Demo/Scenes/UGUIDemo.unity`。
2. 点击 Play。进入时场景中**不显示任何选区**（8 个锚点与实时预览渲染器均隐藏）。

## 场景结构

```
SceneRoot
├── Environment
│   └── Directional Light
├── Gameplay
│   ├── SelectionBoxLive         # 拖拽实时预览渲染器（UGUIBoxRenderer）
│   └── SelectionBoxes
│       └── Anchor_0..7          # 8 个已确认选区渲染器（UGUIBoxRenderer）
├── UI
│   └── UGUIDemoUI
└── Systems
    ├── Main Camera              # Camera + 相机脚本 + SelectionBoxDriver + URP 数据
    ├── EventSystem
    └── DemoController           # UGUIFeatureDemo（场景入口）
```

- 入口组件：`Systems/DemoController` 上的 `UGUIFeatureDemo`。初始化顺序：`Awake` 校验引用（`anchoredRenderers` 8 个槽位、`liveRenderer`、`driver`、`targetCamera`、`rows`、`stats`；缺失时 `Debug.LogError` 并禁用组件）→ 绑定面板行；`OnEnable` 将驱动绑定到 Legacy 输入源与 `liveRenderer`、复位所有锚点并隐藏实时预览；`OnDisable` 取消拖拽并隐藏实时预览。
- 全部接线为 Inspector 静态引用；未使用 `FindObjectOfType` / `Camera.main` 等运行时查找。
- UGUI 渲染对象必须位于 Canvas 下：渲染容器/锚点位于 `UI/<DemoUI>/` 下（嵌套 Canvas），`targetCanvas` 静态指向 UI Canvas，并在创建点调用 `ConfigureScreenOverlay`。
- 8 个锚点位于 `UI/UGUIDemoUI/SelectionBoxes/`（嵌套 Canvas 渲染要求），实时预览组件位于 `Gameplay/SelectionBoxLive` 并引用 Canvas 下的 `SelectionBoxRoot`。

## 预期操作方式

- 在空白区域按住左键拖动：实时预览选区；松开后确认，占用一个槽位并保留在屏幕上。
- 连续创建第 9 个选区时覆盖最旧的槽位（`slot = confirmedCount % 8`），屏幕上始终最多 8 个。
- 右侧面板：渲染参数（填充/描边、颜色与 alpha、线型、虚线、端点、圆角、偏移、动画、排序层、`Space`）；`Clear` 清空所有选区并复位槽位；`Actions`（Reset）恢复默认参数。
- 本系列**只展示渲染**，固定使用 Legacy 输入源，面板中不提供输入模式切换。
- 相机：中键拖动平移，滚轮缩放，`R` 重置视角；WorldXZ 下拖到视口边缘会平移相机。

## 首屏确定结果

- 场景中无可见选区（8 个锚点与 `SelectionBoxLive` 均为隐藏状态）。
- 状态栏：`Space: Screen`、`Rect: 420,240,520,320`、`Last: none`。
- 面板行：`Space`、`Header_Fill`、`Fill`、`FillColor`、`FillAlpha`、`Header_Stroke`、`Header_Dash`、`Stroke`、`StrokeColor`、`StrokeAlpha`、`StrokeWidth`、`Style`、`Dash`、`Gap`、`Animate`、`Speed`、`Header_Layering`、`FillOrder`、`OutlineOrder`、`Actions`、`Clear`、`Radius`、`Caps`、`Offset`。

## 最小验收步骤

1. 打开场景并 Play：场景中不应出现任何选区框。
2. 在空白处按住左键拖动并松开：出现 1 个选区框；连续创建到第 9 个：屏幕上仍为 8 个，第 1 个被第 9 个替换。
3. 修改面板参数（如 `Style`、`StrokeWidth`、`FillColor`、`Radius`）：屏幕上已有选区同步变化，且不会多出重复的选区框。
4. 点击 `Clear`：所有选区消失，状态栏 `Last: cleared`。
5. 切换 `Space` 为 `WorldXZ`：相机移到俯视位置，拖拽创建的选区仍能正常显示；切回 `Screen` 后相机复位。

**预期结果：** 以上 5 步全部成立，控制台无错误/警告。

## 已知问题与限制

- 相机平移/缩放与 `R` 重置使用 Legacy `Input`（项目 Active Input Handling 为 Both）。
- 本系列不提供 Legacy / Input System 切换（仅 Legacy 输入源），以便聚焦渲染能力展示。
