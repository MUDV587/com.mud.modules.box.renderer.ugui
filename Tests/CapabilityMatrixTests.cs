using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MUD.Modules.SelectionBox;

namespace MUD.Modules.SelectionBox.Renderer.UGUI.Tests
{
    public sealed class CapabilityMatrixTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private static SelectionBoxSnapshot VisibleWorldSnapshot()
            => new SelectionBoxSnapshot
            {
                Rect = new SelectionBoxRectData { State = SelectionBoxState.Dragging, Space = SelectionBoxSpace.WorldXZ, Rect = new Rect(-1f, -1f, 2f, 2f) },
                Style = SelectionBoxStyle.DefaultWorld,
                Layering = SelectionBoxLayering.Default,
            };

        [Test]
        public void Supports_Exact_Matrix()
        {
            var go = new GameObject("SelectionBoxCapabilityTest");
            var r = go.AddComponent<UGUISelectionBoxRenderer>();
            try
            {
                var expected = new[]
                {
                    SelectionBoxFeature.Screen,
                    SelectionBoxFeature.WorldXZ,
                    SelectionBoxFeature.Fill,
                    SelectionBoxFeature.Stroke,
                    SelectionBoxFeature.ScreenPixelStroke,
                    SelectionBoxFeature.WorldUnitStroke,
                    SelectionBoxFeature.Layering,
                    SelectionBoxFeature.NineSlice,
                    SelectionBoxFeature.DashedStroke,
                    SelectionBoxFeature.AnimatedDash,
                    SelectionBoxFeature.CornerRadius,
                    SelectionBoxFeature.DashShape,
                    SelectionBoxFeature.StrokeOffset,
                };

                foreach (SelectionBoxFeature f in System.Enum.GetValues(typeof(SelectionBoxFeature)))
                {
                    if (f == SelectionBoxFeature.None) continue;
                    bool want = System.Array.IndexOf(expected, f) >= 0;
                    Assert.AreEqual(want, r.Supports(f), f.ToString());
                }

                Assert.IsTrue(r.Supports(SelectionBoxFeature.Screen | SelectionBoxFeature.Stroke));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Visibility_Follows_Snapshot_And_SetVisible_Gate()
        {
            var go = new GameObject("UGUISelectionBoxRendererTest");
            var r = go.AddComponent<UGUISelectionBoxRenderer>();
            try
            {
                var visible = new SelectionBoxSnapshot
                {
                    Rect = new SelectionBoxRectData { State = SelectionBoxState.Dragging, Space = SelectionBoxSpace.Screen, Rect = new Rect(0f, 0f, 10f, 10f) },
                    Style = SelectionBoxStyle.DefaultScreen,
                    Layering = SelectionBoxLayering.Default,
                };
                Assert.IsFalse(r.IsSupported);
                Assert.IsFalse(r.IsVisible);
                r.Apply(visible);
                Assert.IsTrue(r.IsVisible);
                r.SetVisible(false);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsTrue(r.IsVisible);
                r.Apply(SelectionBoxSnapshot.Hidden);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsFalse(r.IsVisible);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void LateUpdate_Refreshes_WorldRect_AfterCameraMoves()
        {
            var host = new GameObject("UGUISelectionBoxRendererRefreshTest");
            var canvasGo = new GameObject("UGUISelectionBoxRendererRefreshTestCanvas", typeof(RectTransform), typeof(Canvas));
            var camGo = new GameObject("UGUISelectionBoxRendererRefreshTestCamera");
            var rootGo = new GameObject("UGUISelectionBoxRendererRefreshTestRoot", typeof(RectTransform));
            var fillGo = new GameObject("UGUISelectionBoxRendererRefreshTestFill", typeof(RectTransform), typeof(Image));
            var outlineGo = new GameObject("UGUISelectionBoxRendererRefreshTestOutline", typeof(RectTransform), typeof(Image));
            var r = host.AddComponent<UGUISelectionBoxRenderer>();
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            rootGo.transform.SetParent(canvasGo.transform, false);
            fillGo.transform.SetParent(rootGo.transform, false);
            outlineGo.transform.SetParent(rootGo.transform, false);
            var root = rootGo.GetComponent<RectTransform>();
            var fill = fillGo.GetComponent<Image>();
            var outline = outlineGo.GetComponent<Image>();
            try
            {
                var t = typeof(UGUISelectionBoxRenderer);
                t.GetField("targetCanvas", PrivateInstance).SetValue(r, canvas);
                t.GetField("root", PrivateInstance).SetValue(r, root);
                t.GetField("fillImage", PrivateInstance).SetValue(r, fill);
                t.GetField("outlineImage", PrivateInstance).SetValue(r, outline);
                r.ConfigureWorld(cam, 0f);

                r.Apply(VisibleWorldSnapshot());
                var before = root.anchoredPosition;
                cam.transform.position = new Vector3(1f, 0f, -10f);
                t.GetMethod("LateUpdate", PrivateInstance).Invoke(r, null);
                var after = root.anchoredPosition;

                Assert.Greater(Vector2.Distance(before, after), 0.5f);
            }
            finally
            {
                r.Dispose();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void Dispose_DoesNotDestroyHost_And_RestoresImages()
        {
            var host = new GameObject("UGUISelectionBoxRendererDisposeTest");
            var canvasGo = new GameObject("UGUISelectionBoxRendererDisposeTestCanvas", typeof(RectTransform), typeof(Canvas));
            var camGo = new GameObject("UGUISelectionBoxRendererDisposeTestCamera");
            var rootGo = new GameObject("UGUISelectionBoxRendererDisposeTestRoot", typeof(RectTransform));
            var fillGo = new GameObject("UGUISelectionBoxRendererDisposeTestFill", typeof(RectTransform), typeof(Image));
            var outlineGo = new GameObject("UGUISelectionBoxRendererDisposeTestOutline", typeof(RectTransform), typeof(Image));
            var r = host.AddComponent<UGUISelectionBoxRenderer>();
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            rootGo.transform.SetParent(canvasGo.transform, false);
            fillGo.transform.SetParent(rootGo.transform, false);
            outlineGo.transform.SetParent(rootGo.transform, false);
            var root = rootGo.GetComponent<RectTransform>();
            var fill = fillGo.GetComponent<Image>();
            var outline = outlineGo.GetComponent<Image>();
            try
            {
                var t = typeof(UGUISelectionBoxRenderer);
                t.GetField("targetCanvas", PrivateInstance).SetValue(r, canvas);
                t.GetField("root", PrivateInstance).SetValue(r, root);
                t.GetField("fillImage", PrivateInstance).SetValue(r, fill);
                t.GetField("outlineImage", PrivateInstance).SetValue(r, outline);
                r.ConfigureWorld(cam, 0f);

                r.Apply(VisibleWorldSnapshot());
                Assert.IsTrue(root.gameObject.activeSelf);
                Assert.IsTrue(fill.enabled);
                Assert.IsTrue(outline.enabled);
                Assert.IsNotNull(outline.sprite, "outline uses the procedural shader quad");
                Assert.AreEqual(Image.Type.Simple, outline.type);

                r.Dispose();

                Assert.IsTrue(host != null, "Dispose must not destroy the host GameObject");
                Assert.IsFalse(r.IsVisible);
                Assert.IsFalse(fill.enabled);
                Assert.IsFalse(outline.enabled);
                Assert.IsFalse(root.gameObject.activeSelf);
                Assert.IsNull(outline.sprite);
                Assert.AreEqual(Image.Type.Simple, outline.type);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
