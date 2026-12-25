using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MUD.Modules.Box;

namespace MUD.Modules.Box.Renderer.UGUI.Tests
{
    public sealed class CapabilityMatrixTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private static BoxSnapshot VisibleWorldSnapshot()
            => new BoxSnapshot
            {
                Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.WorldXZ, Rect = new Rect(-1f, -1f, 2f, 2f) },
                Style = BoxStyle.DefaultWorld,
                Layering = BoxLayering.Default,
            };

        [Test]
        public void Supports_Exact_Matrix()
        {
            var go = new GameObject("SelectionBoxCapabilityTest");
            var r = go.AddComponent<UGUIBoxRenderer>();
            try
            {
                var expected = new[]
                {
                    BoxFeature.Screen,
                    BoxFeature.WorldXZ,
                    BoxFeature.Fill,
                    BoxFeature.Stroke,
                    BoxFeature.ScreenPixelStroke,
                    BoxFeature.WorldUnitStroke,
                    BoxFeature.Layering,
                    BoxFeature.NineSlice,
                    BoxFeature.DashedStroke,
                    BoxFeature.AnimatedDash,
                    BoxFeature.CornerRadius,
                    BoxFeature.DashShape,
                    BoxFeature.StrokeOffset,
                };

                foreach (BoxFeature f in System.Enum.GetValues(typeof(BoxFeature)))
                {
                    if (f == BoxFeature.None) continue;
                    bool want = System.Array.IndexOf(expected, f) >= 0;
                    Assert.AreEqual(want, r.Supports(f), f.ToString());
                }

                Assert.IsTrue(r.Supports(BoxFeature.Screen | BoxFeature.Stroke));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Visibility_Follows_Snapshot_And_SetVisible_Gate()
        {
            var go = new GameObject("UGUIBoxRendererTest");
            var r = go.AddComponent<UGUIBoxRenderer>();
            try
            {
                var visible = new BoxSnapshot
                {
                    Rect = new BoxRectData { State = BoxState.Dragging, Space = BoxSpace.Screen, Rect = new Rect(0f, 0f, 10f, 10f) },
                    Style = BoxStyle.DefaultScreen,
                    Layering = BoxLayering.Default,
                };
                Assert.IsFalse(r.IsSupported);
                Assert.IsFalse(r.IsVisible);
                r.Apply(visible);
                Assert.IsTrue(r.IsVisible);
                r.SetVisible(false);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsTrue(r.IsVisible);
                r.Apply(BoxSnapshot.Hidden);
                Assert.IsFalse(r.IsVisible);
                r.SetVisible(true);
                Assert.IsFalse(r.IsVisible);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void LateUpdate_Refreshes_WorldRect_AfterCameraMoves()
        {
            var host = new GameObject("UGUIBoxRendererRefreshTest");
            var canvasGo = new GameObject("UGUIBoxRendererRefreshTestCanvas", typeof(RectTransform), typeof(Canvas));
            var camGo = new GameObject("UGUIBoxRendererRefreshTestCamera");
            var rootGo = new GameObject("UGUIBoxRendererRefreshTestRoot", typeof(RectTransform));
            var fillGo = new GameObject("UGUIBoxRendererRefreshTestFill", typeof(RectTransform), typeof(Image));
            var outlineGo = new GameObject("UGUIBoxRendererRefreshTestOutline", typeof(RectTransform), typeof(Image));
            var r = host.AddComponent<UGUIBoxRenderer>();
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
                var t = typeof(UGUIBoxRenderer);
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
        public void OnEnable_Deactivates_Root_While_Hidden()
        {
            var host = new GameObject("UGUIBoxRendererEnableTest");
            var canvasGo = new GameObject("UGUIBoxRendererEnableTestCanvas", typeof(RectTransform), typeof(Canvas));
            var rootGo = new GameObject("UGUIBoxRendererEnableTestRoot", typeof(RectTransform));
            var fillGo = new GameObject("UGUIBoxRendererEnableTestFill", typeof(RectTransform), typeof(Image));
            var outlineGo = new GameObject("UGUIBoxRendererEnableTestOutline", typeof(RectTransform), typeof(Image));
            var r = host.AddComponent<UGUIBoxRenderer>();
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootGo.transform.SetParent(canvasGo.transform, false);
            fillGo.transform.SetParent(rootGo.transform, false);
            outlineGo.transform.SetParent(rootGo.transform, false);
            var root = rootGo.GetComponent<RectTransform>();
            try
            {
                var t = typeof(UGUIBoxRenderer);
                t.GetField("targetCanvas", PrivateInstance).SetValue(r, canvas);
                t.GetField("root", PrivateInstance).SetValue(r, root);
                t.GetField("fillImage", PrivateInstance).SetValue(r, fillGo.GetComponent<Image>());
                t.GetField("outlineImage", PrivateInstance).SetValue(r, outlineGo.GetComponent<Image>());
                Assert.IsTrue(rootGo.activeSelf);

                // No snapshot applied yet: enabling the renderer must deactivate the root.
                t.GetMethod("OnEnable", PrivateInstance).Invoke(r, null);
                Assert.IsFalse(rootGo.activeSelf);
            }
            finally
            {
                r.Dispose();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void Dispose_DoesNotDestroyHost_And_RestoresImages()
        {
            var host = new GameObject("UGUIBoxRendererDisposeTest");
            var canvasGo = new GameObject("UGUIBoxRendererDisposeTestCanvas", typeof(RectTransform), typeof(Canvas));
            var camGo = new GameObject("UGUIBoxRendererDisposeTestCamera");
            var rootGo = new GameObject("UGUIBoxRendererDisposeTestRoot", typeof(RectTransform));
            var fillGo = new GameObject("UGUIBoxRendererDisposeTestFill", typeof(RectTransform), typeof(Image));
            var outlineGo = new GameObject("UGUIBoxRendererDisposeTestOutline", typeof(RectTransform), typeof(Image));
            var r = host.AddComponent<UGUIBoxRenderer>();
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
                var t = typeof(UGUIBoxRenderer);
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
