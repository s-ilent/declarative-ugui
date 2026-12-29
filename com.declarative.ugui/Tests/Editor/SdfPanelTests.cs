// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using Armagan.AUI.Core;
using DeclarativeUGUI.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor.SceneManagement;

namespace DeclarativeUGUI.Tests
{
    public sealed class SdfPanelTests
    {
        [Test]
        public void GradientAndShadowGrammar()
        {
            Assert.IsTrue(AuiBackground.TryParse("linear-gradient(180deg, rgba(255, 0, 0, .5) 0%, #204060 60%, #102030 100%) #eeeeee",out var bg));
            Assert.AreEqual(3,bg.Gradient.Colors.Count);
            Assert.AreEqual(.6f,bg.Gradient.Positions[1],.0001f);
            Assert.AreEqual(.5f,bg.Gradient.Colors[0].A,.0001f);
            Assert.IsFalse(AuiBackground.TryParse("linear-gradient(90deg, #fff 90%, #000 10%)",out _));
            Assert.IsTrue(AuiSdfStyle.TryRadii("2 8 4 12",out var box));
            Assert.AreEqual(2,box.Top);Assert.AreEqual(8,box.Right);Assert.AreEqual(4,box.Bottom);Assert.AreEqual(12,box.Left);
            Assert.IsFalse(AuiSdfStyle.TryRadii("2 -1",out _));
            Assert.IsFalse(AuiSdfStyle.TryRadii("5%",out _));
            Assert.IsTrue(AuiSdfStyle.TryShadows("inset 0 2 3 rgba(0,0,0,.4), 0 4 6 #0008",out var shadows));
            Assert.AreEqual(2,shadows.Count);Assert.IsTrue(shadows[0].Inset);Assert.IsFalse(shadows[1].Inset);
            Assert.IsTrue(AuiBackground.TryParse("sprite(Rounded8) #fff",out var old));
            Assert.AreEqual("Rounded8",old.Sprite);Assert.IsNull(old.Gradient);
            Assert.IsTrue(AuiSdfStyle.TryOverrides("float(_Softness, .5), color(_Fill, rgba(255,0,0,.5)), vector(_HSVShift, 0 0 .2 0)",out var overrides));
            Assert.AreEqual(3,overrides.Count);
            Assert.IsFalse(AuiSdfStyle.TryOverrides("float(_Stencil, 1)",out _));
        }

        static GameObject Sample()
        {
            var path=AssetDatabase.FindAssets("ProceduralGuide",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p=>p.EndsWith("/ProceduralGuide.aui",StringComparison.Ordinal));
            if(path==null)Assert.Ignore("Import the Presentation sample first.");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab);return prefab;
        }

        [Test]
        public void ImportedProceduralGallerySharesSizeIndependentMaterials()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var root=(GameObject)PrefabUtility.InstantiatePrefab(Sample(),scene);
                Image Find(string id)=>root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|"+id+"|button");
                var small=Find("small");var wide=Find("wide");
                var flat=Find("flat");var rounded=Find("rounded");var item=Find("item1");
                Assert.IsTrue(flat.material.IsKeywordEnabled(SdfPanelMaterials.FlatKeyword));
                Assert.IsTrue(rounded.material.IsKeywordEnabled(SdfPanelMaterials.RoundedKeyword));
                foreach(var keyword in new[]{SdfPanelMaterials.FlatKeyword,SdfPanelMaterials.RoundedKeyword})
                {
                    Assert.IsFalse(small.material.IsKeywordEnabled(keyword));
                    Assert.IsFalse(item.material.IsKeywordEnabled(keyword));
                }
                Assert.AreEqual("Declarative uGUI/SDF Panel",small.material.shader.name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(small.material.shader));
                Assert.AreSame(small.material,wide.material);
                Assert.IsNull(small.sprite);Assert.AreEqual(Image.Type.Simple,small.type);
                Assert.AreEqual(3,small.material.GetFloat("_StopCount"));
                Assert.AreEqual(.2f,small.material.GetFloat("_ColorAffectInner"),.001f);
                Assert.AreEqual(Selectable.Transition.ColorTint,small.GetComponent<Button>().transition);
                Assert.AreEqual(.12f,small.GetComponent<Button>().colors.fadeDuration,.001f);
                var glow=root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|wideGlow|panel");
                Assert.AreEqual(0,glow.GetComponent<CanvasGroup>().alpha,.001f);
                Assert.IsFalse(glow.raycastTarget);
                Assert.IsTrue(glow.GetComponent<LayoutElement>().ignoreLayout);
                Assert.AreNotSame(wide.material,glow.material);
                var options=(ViewImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(Sample()));
                if(options.presentationBackend==PresentationBackend.Animator)
                {
                    var animator=wide.GetComponent<Animator>();
                    Assert.IsNotNull(animator);
                    Assert.IsTrue(animator.runtimeAnimatorController.animationClips.Any(clip=>
                        AnimationUtility.GetCurveBindings(clip).Any(binding=>
                            binding.path=="DUI|wideGlow|panel"&&binding.propertyName=="m_Alpha")));
                }
                Assert.AreNotEqual(small.rectTransform.rect.width,wide.rectTransform.rect.width);
                var shadow=small.transform.Find("DUIPART|small|sdf-shadow").GetComponent<Image>();
                Assert.IsFalse(shadow.raycastTarget);Assert.IsTrue(shadow.GetComponent<LayoutElement>().ignoreLayout);
                Assert.AreEqual(1,shadow.material.GetFloat("_ShadowOnly"));
                Assert.IsNotNull(root.GetComponentInChildren<RectMask2D>(true));
                var material=wide.material;float old=wide.rectTransform.rect.width;
                var canvas=root.GetComponentInChildren<Canvas>(true);
                ((RectTransform)canvas.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,800);
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
                Assert.AreSame(material,wide.material);
                Assert.Greater(wide.rectTransform.rect.width,old);
                Assert.AreSame(Find("item1").material,Find("item5").material);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase("flat",false)]
        [TestCase("rounded",true)]
        [TestCase("small",false)]
        public void ImportedTierRendersWithMasksAndCanvasGroup(string id,bool compareContour)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null||
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Requires graphics-enabled built-in Unity.");
            var source=Sample().GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|"+id+"|button");
            var scene=EditorSceneManager.NewPreviewScene();
            var prior=RenderTexture.active;
            var target=RenderTexture.GetTemporary(400,200,24,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(400,200,TextureFormat.RGBA32,false);
            Material full=null;
            try
            {
                var canvasObject=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject,scene);
                var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
                var canvasRect=(RectTransform)canvas.transform;
                canvasRect.sizeDelta=new Vector2(200,100);canvasRect.localScale=Vector3.one*.001f;
                var maskObject=new GameObject("Mask host",typeof(RectTransform),typeof(CanvasGroup));
                maskObject.transform.SetParent(canvasRect,false);
                var maskRect=(RectTransform)maskObject.transform;maskRect.sizeDelta=new Vector2(100,80);
                var group=maskObject.GetComponent<CanvasGroup>();
                var panel=new GameObject("Panel",typeof(RectTransform),typeof(Image));
                panel.transform.SetParent(maskRect,false);
                var image=panel.GetComponent<Image>();
                image.rectTransform.sizeDelta=new Vector2(160,60);
                image.color=source.color;image.material=source.material;
                var cameraObject=new GameObject("Camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
                var camera=cameraObject.GetComponent<Camera>();
                camera.enabled=false;camera.orthographic=true;camera.aspect=2;camera.orthographicSize=.05f;
                camera.transform.position=new Vector3(0,0,-1);camera.nearClipPlane=.01f;camera.farClipPlane=3;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
                camera.targetTexture=target;canvas.worldCamera=camera;

                Color32[] Capture()
                {
                    Canvas.ForceUpdateCanvases();
                    camera.Render();RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,400,200),0,0);pixels.Apply();
                    return pixels.GetPixels32();
                }
                int center=100*400+200, outsideMask=100*400+340;
                var optimized=Capture();
                Assert.Greater(optimized[center].a,100,"Panel must actually render.");
                Assert.Greater(optimized[outsideMask].a,100,"The probe must lie inside the unmasked panel.");
                full=new Material(source.material);
                full.DisableKeyword(SdfPanelMaterials.FlatKeyword);
                full.DisableKeyword(SdfPanelMaterials.RoundedKeyword);
                image.material=full;
                var reference=Capture();
                // Ignore the raster-only straight edges of the flat tier.
                int maxError=0;
                for(int y=50;y<150;y++)for(int x=60;x<340;x++)
                {
                    int k=y*400+x;
                    if(!compareContour&&(x<80||x>320||y<60||y>140))continue;
                    var a=optimized[k];var b=reference[k];
                    maxError=Math.Max(maxError,Math.Max(Math.Abs(a.a-b.a),Math.Abs(a.r-b.r)));
                    maxError=Math.Max(maxError,Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));
                }
                Assert.LessOrEqual(maxError,2,"The specialized tier must preserve the full shader's sampled appearance.");
                image.material=source.material;
                group.alpha=.5f;
                var faded=Capture();
                Assert.AreEqual(optimized[center].a*.5f,faded[center].a,3f);
                group.alpha=1;
                var rectangular=maskObject.AddComponent<RectMask2D>();
                rectangular.softness=new Vector2Int(3,3);
                var clipped=Capture();
                Assert.Greater(clipped[center].a,100);
                Assert.Less(clipped[outsideMask].a,4,"RectMask2D exterior must be clear.");
                UnityEngine.Object.DestroyImmediate(rectangular);
                var graphic=maskObject.AddComponent<Image>();
                var mask=maskObject.AddComponent<Mask>();mask.showMaskGraphic=false;
                graphic.color=Color.white;
                var stencilled=Capture();
                Assert.Greater(stencilled[center].a,100);
                Assert.Less(stencilled[outsideMask].a,4,"Stencil exterior must be clear.");
                // Do not assume stencil copies share the original Material instance.
                foreach(var keyword in new[]{SdfPanelMaterials.FlatKeyword,SdfPanelMaterials.RoundedKeyword})
                    Assert.AreEqual(source.material.IsKeywordEnabled(keyword),image.materialForRendering.IsKeywordEnabled(keyword));
            }
            finally
            {
                RenderTexture.active=prior;
                EditorSceneManager.ClosePreviewScene(scene);
                if(full!=null)UnityEngine.Object.DestroyImmediate(full);
                UnityEngine.Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        [TestCase(.0005f)]
        [TestCase(.001f)]
        [TestCase(.002f)]
        public void WorldSpaceQuadRendersRoundedContourAtDifferentScales(float scale)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null||
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Requires graphics-enabled built-in Unity.");
            var source=Sample().GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|rounded|button");
            var scene=EditorSceneManager.NewPreviewScene();
            var old=RenderTexture.active;var target=RenderTexture.GetTemporary(400,200,24,RenderTextureFormat.ARGB32);
            Texture2D pixels=null;
            try
            {
                var go=new GameObject("SDF test Canvas",typeof(RectTransform),typeof(Canvas));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
                var rect=(RectTransform)go.transform;rect.sizeDelta=new Vector2(200,100);rect.localScale=Vector3.one*scale;
                var panel=new GameObject("SDF test quad",typeof(RectTransform),typeof(Image));
                panel.transform.SetParent(go.transform,false);
                var image=panel.GetComponent<Image>();image.color=Color.white;image.material=source.material;
                image.rectTransform.sizeDelta=new Vector2(160,60);
                var cameraObject=new GameObject("SDF test camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
                var cam=cameraObject.GetComponent<Camera>();cam.enabled=false;cam.orthographic=true;
                cam.transform.position=new Vector3(0,0,-1);cam.orthographicSize=50*scale;cam.aspect=2;
                cam.nearClipPlane=.01f;cam.farClipPlane=3;cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=Color.black;cam.targetTexture=target;canvas.worldCamera=cam;
                Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=target;
                pixels=new Texture2D(400,200,TextureFormat.RGBA32,false);
                pixels.ReadPixels(new Rect(0,0,400,200),0,0);pixels.Apply();
                float center=pixels.GetPixel(200,100).grayscale;
                // TR radius 18 clips a point two layout units from both edges.
                float roundedCorner=pixels.GetPixel(356,156).grayscale;
                Assert.Greater(center,.25f);
                Assert.Less(roundedCorner,center*.5f);
                Assert.Greater(pixels.GetPixel(200,150).grayscale,center*.5f);
                // Change actual geometry without changing material.
                var material=image.material;image.rectTransform.sizeDelta=new Vector2(100,60);
                Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,400,200),0,0);pixels.Apply();
                Assert.AreSame(material,image.material);
                Assert.Less(pixels.GetPixel(350,100).grayscale,.05f);
                Assert.Greater(pixels.GetPixel(200,100).grayscale,.25f);
            }
            finally
            {
                RenderTexture.active=old;if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);
                EditorSceneManager.ClosePreviewScene(scene);RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
