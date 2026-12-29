// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using Armagan.AUI.Editor;
using DeclarativeUGUI.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor.SceneManagement;

namespace Armagan.AUI.Tests
{
    /// <summary>Exercises real imported sample assets. The upstream gallery's RunTests and
    /// actual pointer interactions are separate runtime checks; no mocked Udon heap here.</summary>
    public sealed class AuiGalleryImportTests
    {
        private static string SamplePath(string name)
        {
            var paths = AssetDatabase.FindAssets(name, new[]{"Assets"})
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("/" + name + ".aui", StringComparison.Ordinal)).Distinct().ToArray();
            if (paths.Length == 0) Assert.Ignore("Import the optional Demo sample first: " + name);
            Assert.AreEqual(1, paths.Length, "Only one version of the sample may be installed.");
            return paths[0];
        }

        private static GameObject Load(string path)
        {
            var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
            Assert.IsNotNull(source, "Missing import metadata: " + path);
            Assert.IsFalse(source.hasErrors, string.Join("\n", source.diagnostics.Select(d => d.ToString())));
            var root = AssetDatabase.LoadMainAssetAtPath(path) as GameObject;
            Assert.IsNotNull(root, "Prepare AUI runtime views and finish compilation: " + path);
            Assert.That(RuntimePrefabAudit.Inspect(root), Is.Empty, "Serialized heap and listener audit: " + path);
            return root;
        }

        [TestCase("AuiGallery")]
        [TestCase("NativeRuntimeDemo")]
        [TestCase("AttachDemo")]
        public void WorldSampleHasCompiledProgramsAndConnectedHierarchy(string name)
        {
            var root = Load(SamplePath(name));
            Assert.IsNotNull(root.GetComponentInChildren<Canvas>(true));
            Assert.IsNotNull(root.GetComponentInChildren<GraphicRaycaster>(true));
            Assert.Greater(root.GetComponentsInChildren<Button>(true).Length, 0);
            if (name == "AuiGallery") Assert.Greater(root.GetComponentsInChildren<AuiView>(true).Length, 10);
            if (name == "NativeRuntimeDemo")
            {
                Assert.Greater(root.GetComponentsInChildren<HorizontalLayoutGroup>(true).Length, 0);
                var scroll=root.GetComponentInChildren<ScrollRect>(true);
                Assert.IsNotNull(scroll); Assert.IsNotNull(scroll.verticalScrollbar); Assert.IsNotNull(scroll.verticalScrollbar.handleRect);
                Assert.AreEqual(Vector2.zero,scroll.verticalScrollbar.handleRect.sizeDelta,
                    "The original AUI runtime native scroll uses the same anchor-driven chrome as static imports.");
                Assert.IsNotNull(scroll.content.GetComponent<ContentSizeFitter>());
                Assert.IsNotNull(scroll.viewport.GetComponent<RectMask2D>());
                Assert.IsNotNull(scroll.content.Find("repeat#rows"),"AUI repeat must be inside the native scroll content, not a separate Horizon data grid.");
            }
        }

        [Test]
        public void NativeRuntimePrefabReflowsAtARealCanvasSize()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var asset = Load(SamplePath("NativeRuntimeDemo"));
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                var canvas = instance.GetComponentInChildren<Canvas>();
                var rect = (RectTransform)canvas.transform;
                var slider = instance.GetComponentsInChildren<Slider>(true).Single();
                var sliderRect = (RectTransform)slider.transform;
                var content = (RectTransform)rect.Find("Content");
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                Canvas.ForceUpdateCanvases();
                float before = sliderRect.localPosition.x;
                float width = sliderRect.rect.width;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, rect.rect.width + 140);
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                Canvas.ForceUpdateCanvases();
                // The growing label takes the extra space; the slider stays fixed-width.
                Assert.Greater(sliderRect.localPosition.x, before + 80);
                Assert.AreEqual(width, sliderRect.rect.width, 1f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("AuiGallery")]
        [TestCase("NativeRuntimeDemo")]
        public void RuntimeSampleRendersPanelAndTextPixels(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
                Assert.Ignore("Requires a graphics-enabled built-in-pipeline Unity editor.");
            var scene = EditorSceneManager.NewPreviewScene();
            var old = RenderTexture.active;
            var target = RenderTexture.GetTemporary(512, 512, 24, RenderTextureFormat.ARGB32);
            Texture2D pixels = null;
            try
            {
                var asset = Load(SamplePath(name));
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                var canvas = instance.GetComponentInChildren<Canvas>();
                var cameraObject = new GameObject("Runtime render test camera", typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(((RectTransform)canvas.transform).rect.height,
                    ((RectTransform)canvas.transform).rect.width) * canvas.transform.lossyScale.x * .6f;
                camera.transform.position = canvas.transform.position - Vector3.forward;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.blue;
                camera.nearClipPlane = .01f;
                camera.farClipPlane = 3f;
                camera.targetTexture = target;
                canvas.worldCamera = camera;
                Canvas.ForceUpdateCanvases();
                foreach (var text in instance.GetComponentsInChildren<TextMeshProUGUI>()) text.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels = new Texture2D(512, 512, TextureFormat.RGBA32, false);
                pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                pixels.Apply();
                var data = pixels.GetPixels32();
                Assert.Greater(data.Count(c => c.b < 100 && c.r < 110 && c.g < 110), 10000, "Panel background is missing.");
                Assert.Greater(data.Count(c => c.r > 145 && c.g > 110 && c.b > 85 && c.r > c.b), 80, "Expected light TMP glyphs are missing.");
            }
            finally
            {
                RenderTexture.active = old;
                if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
                EditorSceneManager.ClosePreviewScene(scene);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static long LocalId(UnityEngine.Object obj)
        {
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string _, out long id));
            return id;
        }

        [Test]
        public void NativeRuntimeReimportRetainsUnchangedControlIdentity()
        {
            string path = SamplePath("NativeRuntimeDemo");
            var root = Load(path);
            var button = root.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == "button#ping");
            long objectId = LocalId(button.gameObject), componentId = LocalId(button);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            root = Load(path);
            button = root.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == "button#ping");
            Assert.AreEqual(objectId, LocalId(button.gameObject));
            Assert.AreEqual(componentId, LocalId(button));
        }
    }
}
