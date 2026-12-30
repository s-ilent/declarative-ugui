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
        public void ProceduralTabsKeepThemeTintWithoutSwappingSprite()
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""160"" backend=""native"">
<style>tab { background: #234; border-radius: 5; }</style>
<tabs for=""main""><tab id=""first"" page=""a"">A</tab><tab id=""second"" page=""b"">B</tab></tabs>
<pages id=""main"" default=""a""><page id=""a""/><page id=""b""/></pages></view>";
            var opts=new AuiCompileOptions{ReadFile=_=>null,
                Theme=AuiStyleParser.Parse("tab:selected { background: sprite(Rounded8) #abc; }","theme.auis",AuiStyleTier.Theme)};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.AreEqual("#abc",r.Styles[r.Doc.FindById("first").Index].GetState("selected","background"));
            var invalid=AuiCompiler.Compile(fixture.Replace("</style>","tab:selected { background: sprite(Rounded4) #fff; }</style>"),"Test.aui",opts);
            Assert.IsTrue(invalid.Diagnostics.Items.Any(d=>d.Code=="DUI310"));
        }

        [Test]
        public void NativeModalAndPagesAcceptProceduralChrome()
        {
            const string fixture=@"<view name=""Test"" id=""root"">
              <panel id=""host"" style=""width: 300; height: 200; align: stretch"">
                <tabs id=""tabs"" for=""pages"" style=""height: 32""><tab id=""tabA"" page=""a"">A</tab><tab id=""tabB"" page=""b"">B</tab></tabs>
                <pages id=""pages"" default=""a"" style=""grow: 1; background: #123; border-radius: 8; border: #678; border-width: 1"">
                  <page id=""a""><button id=""open"" open-modal=""details"">Open</button></page><page id=""b""/>
                </pages>
              </panel>
              <modal id=""details"" enabled=""false"" style=""anchor: center; width: 200; height: 120; background: linear-gradient(180deg, #456, #123); border-radius: 8; border: #678; border-width: 1"">
                <button id=""close"" close-modal=""details"">Close</button>
              </modal></view>";
            var r=AuiCompiler.Compile(fixture,"Test.aui",new AuiCompileOptions{AuthoringOnly=true,ReadFile=_=>null});
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            foreach(var id in new[]{"pages","details"})
                Assert.IsTrue(AuiSdfStyle.Uses(r.Styles[r.Doc.FindById(id).Index]));
        }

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

        [Test]
        public void FeatherGrammarAndRecipeGeometry()
        {
            Assert.IsTrue(AuiSdfStyle.TryFeather("12 36",out var e));
            Assert.AreEqual(12,e.Top);Assert.AreEqual(36,e.Right);
            Assert.AreEqual(12,e.Bottom);Assert.AreEqual(36,e.Left);
            Assert.IsTrue(AuiSdfStyle.TryFeather("12 36 18 0",out e));
            Assert.AreEqual(0,e.Left);Assert.AreEqual(18,e.Bottom);
            Assert.IsTrue(AuiSdfStyle.TryFeather("none",out _));
            Assert.IsFalse(AuiSdfStyle.TryFeather("12 -1",out _));
            Assert.IsFalse(AuiSdfStyle.TryFeather("12%",out _));
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var painter=new SdfPanelMaterials("Feather test",preview:true);
                var s=new AuiResolvedStyle();
                s.Values["background"]="rgba(0,0,0,.8)";
                s.Values["border-radius"]="14";
                s.Values["background-feather"]="12 36 18 6";
                s.Values["border"]="#fff";
                Image Create(float width)
                {
                    var go=new GameObject("Owner",typeof(RectTransform),typeof(Image));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    var image=go.GetComponent<Image>();image.rectTransform.sizeDelta=new Vector2(width,60);
                    image.raycastTarget=true;painter.Paint(image,s);
                    Assert.AreEqual(new Vector2(width,60),image.rectTransform.sizeDelta);
                    Assert.IsTrue(image.raycastTarget);
                    Assert.AreEqual(0,image.material.GetColor("_Fill").a);
                    var part=go.transform.GetChild(0).GetComponent<Image>();
                    Assert.IsFalse(part.raycastTarget);
                    Assert.IsTrue(part.GetComponent<LayoutElement>().ignoreLayout);
                    Assert.AreEqual(new Vector2(-8,-20),part.rectTransform.offsetMin);
                    Assert.AreEqual(new Vector2(38,14),part.rectTransform.offsetMax);
                    Assert.IsTrue(part.material.IsKeywordEnabled(SdfPanelMaterials.FeatherKeyword));
                    Assert.AreEqual(.8f,part.material.GetColor("_Fill").a,.001f);
                    Assert.AreEqual(1,part.material.GetColor("_Border1Color").a);
                    return part;
                }
                var small=Create(100);var wide=Create(320);
                Assert.AreSame(small.material,wide.material);
                Assert.AreEqual(new Vector4(6,36,18,12),small.material.GetVector("_FeatherEdges"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene);SdfPanelMaterials.PrunePreview(); }
        }

        [TestCase(true,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Udon)]
        public void FeatheredPanelUsesSharedCompilerContract(bool authoring,AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""160"" backend=""native"">
<panel id=""dialogue"" style=""width: 160; height: 70; background: rgba(0,0,0,.8); border-radius: 12; background-feather: 12 36 18 6"">
<text id=""message"">Dialogue</text></panel></view>";
            var opts=new AuiCompileOptions{AuthoringOnly=authoring,RuntimeTarget=target,ReadFile=_=>null};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsTrue(AuiSdfStyle.HasFeather(r.Styles[r.Doc.FindById("dialogue").Index],out _));
            var invalid=AuiCompiler.Compile(fixture.Replace("id=\"dialogue\"","id=\"dialogue\" clip=\"true\""),"Test.aui",opts);
            Assert.IsTrue(invalid.Diagnostics.Items.Any(d=>d.Code=="DUI310"));
        }

        [Test]
        public void FeatherPixelsExtendBeyondOwnerAndRespectMasks()
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null||
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Requires graphics-enabled built-in Unity.");
            var scene=EditorSceneManager.NewPreviewScene();
            var prior=RenderTexture.active;
            var target=RenderTexture.GetTemporary(400,200,24,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(400,200,TextureFormat.RGBA32,false);
            try
            {
                var canvasObject=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject,scene);
                var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
                var canvasRect=(RectTransform)canvas.transform;
                canvasRect.sizeDelta=new Vector2(200,100);canvasRect.localScale=Vector3.one*.001f;
                var maskObject=new GameObject("Mask host",typeof(RectTransform),typeof(CanvasGroup));
                maskObject.transform.SetParent(canvasRect,false);
                var maskRect=(RectTransform)maskObject.transform;maskRect.sizeDelta=new Vector2(110,80);
                var panel=new GameObject("Owner",typeof(RectTransform),typeof(Image));
                panel.transform.SetParent(maskRect,false);
                var image=panel.GetComponent<Image>();image.rectTransform.sizeDelta=new Vector2(80,28);
                var s=new AuiResolvedStyle();s.Values["background"]="rgba(0,0,0,.8)";
                s.Values["border-radius"]="10";s.Values["background-feather"]="12 40 22 10";
                new SdfPanelMaterials("Pixel test",preview:true).Paint(image,s);
                var cameraObject=new GameObject("Camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
                var camera=cameraObject.GetComponent<Camera>();
                camera.enabled=false;camera.orthographic=true;camera.aspect=2;camera.orthographicSize=.05f;
                camera.transform.position=new Vector3(0,0,-1);camera.nearClipPlane=.01f;camera.farClipPlane=3;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
                camera.targetTexture=target;canvas.worldCamera=camera;
                Color32[] Capture()
                {
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,400,200),0,0);pixels.Apply();return pixels.GetPixels32();
                }
                int At(int x,int y)=>y*400+x;
                var a=Capture();
                Assert.AreEqual(204,a[At(200,100)].a,4);
                Assert.AreEqual(a[At(200,100)].a,a[At(230,100)].a,3,"Uniform interior.");
                Assert.Greater(a[At(320,100)].a,90,"Right feather extends beyond owner.");
                Assert.Less(a[At(320,100)].a,120);
                Assert.Less(a[At(80,100)].a,4,"Short left feather has ended.");
                Assert.Less(a[At(370,100)].a,4,"Entire right feather has ended.");
                var group=maskObject.GetComponent<CanvasGroup>();group.alpha=.5f;
                Assert.AreEqual(a[At(320,100)].a*.5f,Capture()[At(320,100)].a,4);
                group.alpha=1;
                var mask=maskObject.AddComponent<RectMask2D>();
                Assert.Less(Capture()[At(320,100)].a,4,"Ancestor RectMask2D clips expanded pixels.");
                UnityEngine.Object.DestroyImmediate(mask);
                var graphic=maskObject.AddComponent<Image>();graphic.color=Color.white;
                var stencil=maskObject.AddComponent<Mask>();stencil.showMaskGraphic=false;
                var clipped=Capture();
                Assert.Greater(clipped[At(200,100)].a,180);
                Assert.Less(clipped[At(320,100)].a,4,"Ancestor stencil clips expanded pixels.");
            }
            finally
            {
                RenderTexture.active=prior;EditorSceneManager.ClosePreviewScene(scene);
                UnityEngine.Object.DestroyImmediate(pixels);RenderTexture.ReleaseTemporary(target);
                SdfPanelMaterials.PrunePreview();
            }
        }

        [Test]
        public void ProceduralMaterialsShareEquivalentRecipesWithoutMergingVisibleDifferences()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var painter=new SdfPanelMaterials("Recipe equivalence test",preview:true);
                Material Paint(params string[] declarations)
                {
                    var s=new AuiResolvedStyle();
                    for(int i=0;i<declarations.Length;i+=2)s.Values[declarations[i]]=declarations[i+1];
                    var go=new GameObject("Panel",typeof(RectTransform),typeof(Image));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    var image=go.GetComponent<Image>();
                    painter.Paint(image,s);
                    return image.material;
                }
                var plain=Paint("background","#123","border-radius","0");
                var equivalent=Paint("background","#abc","border-radius","0","corner-curve","cubic",
                    "border","#f00","border-width","0","border2-color","#0f00","border2-width","12",
                    "box-shadow","inset 8 7 6 #f000","bevel","4 3 2 #fff0",
                    "radial-overlay",".2 .3 .4 .5 .6 #fff0","hsv-gradient","90 0 0 0",
                    "shader-properties","float(_Softness, 0), color(_Fill, #fff), float(_ColorAffectInner, .5)");
                Assert.AreSame(plain,equivalent,"Disabled decoration and vertex tint cannot split square materials.");
                Assert.IsTrue(plain.IsKeywordEnabled(SdfPanelMaterials.FlatKeyword));
                var gradient=Paint("background","linear-gradient(90deg, #123, #456)","border-radius","6");
                var sameGradient=Paint("background","linear-gradient(450deg, #123 0%, #456 100%) #abc","border-radius","6",
                    "shader-properties","color(_Fill, #f00)");
                Assert.AreSame(gradient,sameGradient,"A gradient replaces _Fill; trailing tint is per Image.");
                Assert.AreNotSame(gradient,Paint("background","linear-gradient(90deg, #123, #457)","border-radius","6"));
                Assert.AreNotSame(gradient,Paint("background","linear-gradient(90deg, #123, #456)","border-radius","6.01"));
                var inner=Paint("background","#123","border-radius","6","border","#f000","border-width","4",
                    "border2-color","#fff","border2-width","2");
                var innerEquivalent=Paint("background","#abc","border-radius","6","border","#0f00","border-width","4",
                    "border2-color","#fff","border2-width","2");
                Assert.AreSame(inner,innerEquivalent);
                Assert.AreEqual(4,inner.GetVector("_BorderWidths").x,"Invisible first band still offsets the visible second band.");
                Assert.AreNotSame(inner,Paint("background","#123","border-radius","6","border2-color","#fff","border2-width","2"));
                var upper=Paint("background","#123","border-radius","6","box-shadow","inset 0 2 4 #0008","bevel","0 1 3 #fff8");
                var lower=Paint("background","#123","border-radius","6","box-shadow","inset 0 0 0 #0000, inset 0 2 4 #0008","bevel","0 1 3 #fff8");
                Assert.AreNotSame(upper,lower,"Shadow slots must retain order relative to bevel.");
                var visibleOverride=Paint("background","#123","border-radius","0","shader-properties","color(_Fill, #f00)");
                Assert.AreNotSame(plain,visibleOverride,"Active typed overrides remain distinct.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                SdfPanelMaterials.PrunePreview();
            }
        }

        [Test]
        public void ProceduralReportCountsMaterialObjectsWithoutInstantiatingStencilCopies()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            Material shared=null,duplicate=null,shadow=null;
            try
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(SdfPanelMaterials.ShaderPath);
                Assert.IsNotNull(shader);
                shared=new Material(shader){name="sdf-test"};
                shared.EnableKeyword(SdfPanelMaterials.RoundedKeyword);
                duplicate=new Material(shared){name=shared.name};
                shadow=new Material(shader){name="sdf-shadow-test"};
                shadow.SetFloat("_ShadowOnly",1);
                shadow.EnableKeyword(SdfPanelMaterials.CircularShadowKeyword);
                var root=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                Image Add(string name,Transform parent,Material material)
                {
                    var go=new GameObject(name,typeof(RectTransform),typeof(Image));
                    go.transform.SetParent(parent,false);
                    var image=go.GetComponent<Image>();image.material=material;
                    return image;
                }
                var stencil=Add("Mask",root.transform,null);
                stencil.gameObject.AddComponent<Mask>();
                var clipped=new GameObject("Clip",typeof(RectTransform),typeof(RectMask2D));
                clipped.transform.SetParent(stencil.transform,false);
                var visible=Add("Visible",clipped.transform,shared);
                var hidden=Add("Hidden",clipped.transform,shared);
                hidden.gameObject.SetActive(false);
                var other=Add("Duplicate",root.transform,duplicate);
                other.type=Image.Type.Tiled;
                var exterior=Add("Shadow",root.transform,shadow);
                var report=SdfPanelReport.Inspect(root);
                Assert.AreEqual(4,report.Images);
                Assert.AreEqual(3,report.Active);
                Assert.AreEqual(3,report.Materials.Length);
                Assert.AreEqual(2,report.Materials.Single(x=>x.Material==shared).Images);
                Assert.AreEqual(1,report.Materials.Single(x=>x.Material==shared).Active);
                Assert.AreEqual("Rounded",report.Materials.Single(x=>x.Material==shared).Tier);
                Assert.AreEqual(1,report.DuplicateKeys);
                Assert.AreEqual(1,report.Exterior);
                Assert.AreEqual(2,report.StencilMasked);
                Assert.AreEqual(2,report.RectMasked);
                Assert.AreEqual(1,report.CanvasContexts);
                Assert.AreEqual(1,report.OtherGraphics);
                Assert.IsTrue(report.Issues.Any(x=>x.Contains("Duplicate")));
                Assert.IsTrue(report.Issues.Any(x=>x.Contains("Shadow")));
                Assert.AreSame(shared,visible.material);
                Assert.AreSame(shadow,exterior.material);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                if(shared!=null)UnityEngine.Object.DestroyImmediate(shared);
                if(duplicate!=null)UnityEngine.Object.DestroyImmediate(duplicate);
                if(shadow!=null)UnityEngine.Object.DestroyImmediate(shadow);
            }
        }

        [Test]
        public void GeometryStateWeightsPreserveThreeIndependentParameters()
        {
            var s=new AuiResolvedStyle();
            s.Values["border-radius"]="2 6 2 6";s.Values["border-width"]="1";s.Values["border2-width"]="1";
            s.States["hover"]=new System.Collections.Generic.Dictionary<string,string>{{"border-radius","18 22 18 22"},{"border-width","4"},{"border2-width","2"}};
            s.States["pressed"]=new System.Collections.Generic.Dictionary<string,string>{{"border-radius","10 14 10 14"},{"border-width","2"},{"border2-width","0"}};
            Assert.IsTrue(AuiSdfMorph.TryCreate(s,out var morph));
            CollectionAssert.AreEqual(new[]{0f,0f,.5f},morph.State(s,"normal"));
            CollectionAssert.AreEqual(new[]{1f,1f,1f},morph.State(s,"hover"));
            var press=morph.State(s,"pressed");
            Assert.AreEqual(.5f,press[0],.00001f);Assert.AreEqual(1f/3,press[1],.00001f);Assert.AreEqual(0,press[2]);
            CollectionAssert.AreEqual(morph.State(s,"normal"),morph.State(s,"disabled"));
            s.States["pressed"]["border-radius"]="10 12 10 14";
            Assert.IsFalse(AuiSdfMorph.TryCreate(s,out _),"Non-collinear corner motion is not representable.");
        }

        const string MorphFixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"">
<style>
.morph { background: #335577; width: 180; height: 48; border-radius: 2; border: #fff; border-width: 1; transition: all 180ms linear; }
.morph:hover { border-radius: 18; border-width: 4; }
.morph:pressed { border-radius: 10; border-width: 2; }
</style><button id=""target"" class=""morph"" animate=""true"">Shape</button></view>";

        [Test]
        public void MorphUsesTheAuthoringCascadeButNotRuntimeBindings()
        {
            var r=AuiCompiler.Compile(MorphFixture,"Test.aui",new AuiCompileOptions{AuthoringOnly=true,ReadFile=_=>null});
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var style=r.Styles[r.Doc.FindById("target").Index];
            Assert.AreEqual("18",style.GetState("hover","border-radius"));
            Assert.IsTrue(AuiSdfMorph.TryCreate(style,out _));
            CollectionAssert.AreEqual(new[]{"background"},NativeMotion.Properties(style).ToArray());
            var runtime=AuiCompiler.Compile(MorphFixture,"Test.aui",new AuiCompileOptions{ReadFile=_=>null});
            Assert.IsTrue(runtime.HasErrors,"Do not silently accept geometry states on the original runtime.");
        }

        [TestCase("border-radius: 10;","border-radius: 10 12 10 10;")]
        [TestCase("animate=\"true\"","")]
        [TestCase("border-width: 4;","border-width: 4; background: #fff;")]
        [TestCase("border-width: 1;","border-width: 1; box-shadow: 0 4 5 #0008;")]
        public void UnsupportedMorphContractsHaveActionableErrors(string from,string to)
        {
            var r=AuiCompiler.Compile(MorphFixture.Replace(from,to),"Test.aui",new AuiCompileOptions{AuthoringOnly=true,ReadFile=_=>null});
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI310"),string.Join("\n",r.Diagnostics.Items));
        }

        [Test]
        public void ImportedMorphButtonsShareImmutableEndpointMaterial()
        {
            var root=Sample();
            Image Find(string id)=>root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|"+id+"|button");
            var small=Find("morphSmall");var wide=Find("morphWide");
            Assert.AreSame(small.material,wide.material);
            Assert.IsTrue(small.material.IsKeywordEnabled(SdfPanelMaterials.CircularMorphKeyword));
            Assert.IsTrue(Find("morphCubic").material.IsKeywordEnabled(SdfPanelMaterials.MorphKeyword));
            Assert.IsFalse(small.material.IsKeywordEnabled(SdfPanelMaterials.FlatKeyword));
            Assert.IsFalse(small.material.IsKeywordEnabled(SdfPanelMaterials.RoundedKeyword));
            Assert.AreEqual(new Vector4(2,6,2,6),small.material.GetVector("_Radii"));
            Assert.AreEqual(new Vector4(18,22,18,22),small.material.GetVector("_MorphRadii"));
            Assert.AreEqual(new Vector4(1,4,0,2),small.material.GetVector("_MorphWidths"));
            var importer=(ViewImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(root));
            if(importer.presentationBackend!=PresentationBackend.Animator)return;
            var clips=small.GetComponent<Animator>().runtimeAnimatorController.animationClips;
            float R(string state)=>AnimationUtility.GetEditorCurve(clips.Single(c=>c.name.EndsWith("-clip-"+state,StringComparison.Ordinal)),EditorCurveBinding.FloatCurve("",typeof(Image),"m_Color.r")).Evaluate(0);
            Assert.AreEqual(0,R("normal"),.001f);Assert.AreEqual(1,R("hover"),.001f);Assert.AreEqual(.5f,R("pressed"),.001f);
            Assert.IsTrue(clips.All(c=>AnimationUtility.GetObjectReferenceCurveBindings(c).All(v=>v.propertyName!="m_Sprite")));
        }

        [Test]
        public void NativeControlPartsSharePanelGrammarAndRejectUnsupportedTargets()
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"">
<style>
.level { height: 32; background: #26394d; border-radius: 3; fill-background: linear-gradient(90deg, #369, #6cc);
 thumb-background: #ddd; thumb-border-radius: 10; transition: thumb-background .12s linear; }
.level:hover { thumb-background: #fff; }
</style><slider id=""level"" class=""level"" value="".5""/></view>";
            var opts=new AuiCompileOptions{AuthoringOnly=true,ReadFile=_=>null};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var style=r.Styles[r.Doc.FindById("level").Index];
            Assert.IsNotNull(AuiSdfStyle.Part(style,"fill").Background.Gradient);
            Assert.AreEqual("10",AuiSdfStyle.Part(style,"thumb").Get("border-radius"));
            Assert.AreEqual("#fff",AuiSdfStyle.Part(style,"thumb").GetState("hover","background"));
            foreach(var invalid in new[]{fixture.Replace("thumb-border-radius: 10","thumb-border-radius: -1"),
                fixture.Replace("thumb-background: #fff","fill-background: #fff"),
                fixture.Replace("thumb-background: #ddd;",""),
                fixture.Replace("thumb-background: #ddd","thumb-background: sprite(Circle) #ddd")})
                Assert.IsTrue(AuiCompiler.Compile(invalid,"Test.aui",opts).HasErrors,invalid);
            var runtime=AuiCompiler.Compile(fixture.Replace(" value=\".5\"","").Replace("id=\"level\"","id=\"level\" bind=\"{level}\""),"Test.aui",new AuiCompileOptions{ReadFile=_=>null});
            Assert.IsFalse(runtime.HasErrors,string.Join("\n",runtime.Diagnostics.Items));
            CollectionAssert.Contains(runtime.Rules.DeclProp,AuiRuleTable.PROP_FILL_BG);
            CollectionAssert.Contains(runtime.Rules.DeclProp,AuiRuleTable.PROP_THUMB_BG);
            Assert.AreEqual(7,AuiRuleTable.AnimIndex(AuiRuleTable.PROP_FILL_BG));
            Assert.AreEqual(8,AuiRuleTable.AnimIndex(AuiRuleTable.PROP_THUMB_BG));
        }

        [TestCase(AuiRuntimeTarget.Managed)]
        [TestCase(AuiRuntimeTarget.Udon)]
        public void RuntimeProgressUsesOneWayFloatBinding(AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"">
<slider id=""level"" bind=""{amount}"" style=""height: 32""/>
<progress id=""meter"" bind=""{amount}"" style=""background: #123; border-radius: 6; fill-background: #6cc; fill-border-radius: 6""/>
<progress id=""constant"" min=""10"" max=""20"" value=""17""/></view>";
            var opts=new AuiCompileOptions{RuntimeTarget=target,ReadFile=_=>null};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            int meter=r.Map.Elem(r.Doc.FindById("meter"),0);
            Assert.AreEqual(-1,r.Map.SignalOf[meter]);
            StringAssert.Contains("public float Amount",r.GeneratedSource);
            StringAssert.Contains("elemSliders["+meter+"].SetValueWithoutNotify(",r.GeneratedSource);
            StringAssert.Contains("Amount = elemSliders[",r.GeneratedSource);
            CollectionAssert.Contains(r.Rules.DeclProp,AuiRuleTable.PROP_FILL_BG);
            foreach(var invalid in new[]{fixture.Replace("bind=\"{amount}\" style=\"background","bind=\"{amount}\" value=\".5\" style=\"background"),
                fixture.Replace("max=\"20\"","max=\"10\""),
                fixture.Replace("value=\"17\"","value=\"21\"")})
                Assert.IsTrue(AuiCompiler.Compile(invalid,"Test.aui",opts).HasErrors,invalid);
        }

        [TestCase(AuiRuntimeTarget.Managed)]
        [TestCase(AuiRuntimeTarget.Udon)]
        public void RuntimeTogglePartsUseExistingSelectionAndTintChannels(AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"">
<style>.check { box-background: #234; box-border-radius: 4; mark-background: #9dc; mark-border-radius: 3;
 transition: box-background .12s linear, mark-background .12s linear; }
.check:selected { box-background: #467; mark-background: #fff; }
.check:disabled { mark-background: #888; }</style>
<toggle id=""check"" class=""check"" bind=""{checked}"">Monitor</toggle></view>";
            var opts=new AuiCompileOptions{RuntimeTarget=target,ReadFile=_=>null};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            int e=r.Map.Elem(r.Doc.FindById("check"),0);
            Assert.GreaterOrEqual(r.Map.SignalOf[e],0);
            Assert.IsTrue((AuiLayoutTables.Build(r).Flags[e]&AuiLayoutTables.LF_TOGGLE_PARTS)!=0);
            CollectionAssert.Contains(r.Rules.DeclProp,AuiRuleTable.PROP_BOX_BG);
            CollectionAssert.Contains(r.Rules.DeclProp,AuiRuleTable.PROP_MARK_BG);
            Assert.AreEqual(9,AuiRuleTable.AnimIndex(AuiRuleTable.PROP_BOX_BG));
            Assert.AreEqual(10,AuiRuleTable.AnimIndex(AuiRuleTable.PROP_MARK_BG));
            StringAssert.Contains("SetToggle("+e+", ",r.GeneratedSource);
            foreach(var invalid in new[]{fixture.Replace("box-background: #234;",""),
                fixture.Replace("mark-background: #9dc","mark-background: sprite(Circle) #9dc"),
                fixture.Replace("id=\"check\"","id=\"check\" icon=\"check\"")})
                Assert.IsTrue(AuiCompiler.Compile(invalid,"Test.aui",opts).HasErrors,invalid);
        }

        [TestCase(AuiRuntimeTarget.Managed)]
        [TestCase(AuiRuntimeTarget.Udon)]
        public void RuntimeSelectRecipesProjectToOptionsIncludingReservedRows(AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""180"">
<style>
.pick { background: #123; border-radius: 5; popup-background: #234; popup-border-radius: 8;
 option-background: linear-gradient(90deg, #234, #345); option-border-radius: 4;
 selection-background: #9dc; selection-border-radius: 3;
 transition: popup-background .12s linear, option-background .1s linear, selection-background .1s linear; }
.pick:hover { popup-background: #ccc; option-background: #fff; }
.pick:selected { option-background: #9dc; selection-background: #fff; }
</style><select id=""pick"" class=""pick"" bind=""{choice}"" max=""3""><option id=""first"">One</option><option id=""second"">Two</option></select></view>";
            var opts=new AuiCompileOptions{RuntimeTarget=target,ReadFile=_=>null};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var owner=r.Doc.FindById("pick");
            Assert.AreEqual(3,owner.Children.Count);
            var themed=new AuiCompileOptions{RuntimeTarget=target,ReadFile=_=>null,
                Theme=AuiStyleParser.Parse("select { background: sprite(Rounded8) #123; } select:hover { border: #abc; }","theme.auis",AuiStyleTier.Theme)};
            var withTheme=AuiCompiler.Compile(fixture,"Test.aui",themed);
            Assert.IsFalse(withTheme.HasErrors,string.Join("\n",withTheme.Diagnostics.Items));
            Assert.IsNull(withTheme.Styles[withTheme.Doc.FindById("pick").Index].GetState("hover","border"));
            Assert.IsTrue(AuiCompiler.Compile(fixture.Replace("popup-background: #ccc","border: #fff; popup-background: #ccc"),"Test.aui",opts).HasErrors);
            CollectionAssert.Contains(r.Rules.DeclProp,AuiRuleTable.PROP_POPUP_BG);
            Assert.AreEqual(11,AuiRuleTable.AnimIndex(AuiRuleTable.PROP_POPUP_BG));
            foreach(var option in owner.Children)
            {
                int e=r.Map.Elem(option,0);
                Assert.GreaterOrEqual(r.Map.SignalOf[e],0);
                bool HasRule(int state,int prop)
                {
                    for(int i=0;i<r.Rules.RuleNode.Length;i++)
                        if(r.Rules.RuleNode[i]==option.Index&&r.Rules.RuleState[i]==state)
                            for(int j=r.Rules.RuleDeclStart[i];j<r.Rules.RuleDeclStart[i]+r.Rules.RuleDeclCount[i];j++)
                                if(r.Rules.DeclProp[j]==prop)return true;
                    return false;
                }
                Assert.IsTrue(HasRule(AuiRuleTable.STATE_NORMAL,AuiRuleTable.PROP_BG));
                Assert.IsTrue(HasRule(AuiRuleTable.STATE_HOVER,AuiRuleTable.PROP_BG));
                Assert.IsTrue(HasRule(AuiRuleTable.STATE_SELECTED,AuiRuleTable.PROP_MARK_BG));
            }
            Assert.IsTrue(AuiCompiler.Compile(fixture.Replace("option-background: #fff","option-background: linear-gradient(90deg, #fff, #000)"),"Test.aui",opts).HasErrors);
        }

        [TestCase(AuiRuntimeTarget.Managed)]
        [TestCase(AuiRuntimeTarget.Udon)]
        public void RuntimeInputSupportsProceduralChromeAndEditingState(AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"">
<style>
.field { background: linear-gradient(180deg, #263a4b, #172532); border-radius: 6;
 border: #789; border-width: 1; transition: background .12s linear; }
.field:hover { background: #abc; }
.field:pressed { background: #789; }
.field:selected { background: #bde; color: #fff; }
.field:disabled { opacity: .5; }
</style><input id=""search"" class=""field"" bind=""{query}"" placeholder=""Search"" maxlength=""32""/></view>";
            var opts=new AuiCompileOptions{RuntimeTarget=target,ReadFile=_=>null,
                Theme=AuiStyleParser.Parse("input { background: sprite(Rounded8) #123; } input:hover { border: #abc; }","theme.auis",AuiStyleTier.Theme)};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var node=r.Doc.FindById("search");
            var style=r.Styles[node.Index];
            Assert.IsTrue(AuiSdfStyle.Uses(style));
            Assert.IsNull(style.GetState("hover","border"));
            Assert.AreEqual("#bde",style.GetState("selected","background"));
            Assert.GreaterOrEqual(r.Map.SignalOf[r.Map.Elem(node,0)],0);
            CollectionAssert.Contains(r.Rules.RuleState,AuiRuleTable.STATE_SELECTED);
            Assert.IsTrue(AuiCompiler.Compile(fixture.Replace("background: #bde","border: #bde"),"Test.aui",opts).HasErrors);
        }

        [TestCase(true,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Udon)]
        public void ScrollbarPartsSharePanelGrammarButRejectUnsupportedStates(bool authoring,AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""320"" height=""200"" backend=""native"">
<style>
scroll { height: 120; scrollbar-track-background: #223; scrollbar-track-border-radius: 5;
 scrollbar-thumb-background: linear-gradient(90deg, #345, #678); scrollbar-thumb-border-radius: 4; }
</style>
<scroll id=""list""><panel id=""row"" style=""height: 300; background: #333""/></scroll></view>";
            var opts=new AuiCompileOptions{AuthoringOnly=authoring,RuntimeTarget=target,ReadFile=_=>null};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var s=r.Styles[r.Doc.FindById("list").Index];
            Assert.IsNotNull(AuiSdfStyle.Part(s,"scrollbar-track"));
            Assert.IsNotNull(AuiSdfStyle.Part(s,"scrollbar-thumb").Background.Gradient);
            foreach(var invalid in new[]{
                fixture.Replace("scrollbar-track-background: #223;",""),
                fixture.Replace("</style>","scroll:hover { scrollbar-thumb-background: #fff; }</style>"),
                fixture.Replace("scrollbar-thumb-border-radius: 4;","scrollbar-thumb-border-radius: 4; scrollbar-thumb-box-shadow: 0 2 3 #0008;"),
                fixture.Replace("scroll {","panel {").Replace("<scroll id=","<panel id=").Replace("</scroll>","</panel>")})
                Assert.IsTrue(AuiCompiler.Compile(invalid,"Test.aui",opts).HasErrors,invalid);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScrollbarFactoryPreservesNativeGeometryWhenRepainting(bool horizontal)
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var root=new GameObject("Scroll",typeof(RectTransform),typeof(ScrollRect));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                RectTransform Child(string name,Transform parent)
                {
                    var go=new GameObject(name,typeof(RectTransform));
                    go.transform.SetParent(parent,false);
                    return (RectTransform)go.transform;
                }
                var scroll=root.GetComponent<ScrollRect>();
                scroll.horizontal=horizontal;scroll.vertical=!horizontal;
                var track=Child("Track",root.transform);
                var area=Child("Slide",track);
                var handle=Child("Handle",area);
                var trackImage=track.gameObject.AddComponent<Image>();
                var handleImage=handle.gameObject.AddComponent<Image>();
                var bar=track.gameObject.AddComponent<Scrollbar>();
                var painter=new SdfPanelMaterials("Scrollbar fixture",preview:true);
                var style=new AuiResolvedStyle();
                style.Values["scrollbar-track-background"]="#223";
                style.Values["scrollbar-track-border-radius"]="5";
                style.Values["scrollbar-thumb-background"]="linear-gradient(90deg, #345, #678)";
                style.Values["scrollbar-thumb-border-radius"]="4";
                HorizonLayout.ScrollbarChrome(scroll,track,trackImage,area,handle,handleImage,bar,true,true,painter,style);
                Assert.AreSame(bar,horizontal?scroll.horizontalScrollbar:scroll.verticalScrollbar);
                Assert.IsNull(horizontal?scroll.verticalScrollbar:scroll.horizontalScrollbar);
                Assert.AreSame(handle,bar.handleRect);
                Assert.AreSame(handleImage,bar.targetGraphic);
                Assert.IsNull(trackImage.sprite);Assert.IsNull(handleImage.sprite);
                var trackMaterial=trackImage.material;
                var handleMaterial=handleImage.material;
                var min=track.offsetMin;var max=track.offsetMax;
                bar.size=.25f;bar.SetValueWithoutNotify(.4f);
                var handleMin=handle.anchorMin;var handleMax=handle.anchorMax;
                HorizonLayout.PaintScrollbarChrome(trackImage,handleImage,painter,style);
                Assert.AreSame(trackMaterial,trackImage.material);
                Assert.AreSame(handleMaterial,handleImage.material);
                Assert.AreEqual(min,track.offsetMin);Assert.AreEqual(max,track.offsetMax);
                Assert.AreEqual(handleMin,handle.anchorMin);Assert.AreEqual(handleMax,handle.anchorMax);
                Assert.AreEqual(.4f,bar.value,.0001f);
                HorizonLayout.PaintScrollbarChrome(trackImage,handleImage,painter,new AuiResolvedStyle());
                Assert.AreNotSame(trackMaterial,trackImage.material);
                Assert.AreNotSame(handleMaterial,handleImage.material);
                Assert.AreEqual(Image.Type.Sliced,trackImage.type);
                Assert.AreEqual(Image.Type.Sliced,handleImage.type);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                SdfPanelMaterials.PrunePreview();
            }
        }

        [Test]
        public void ImportedScrollbarKeepsNativeHandleAndFullQuadMaterials()
        {
            var scroll=Sample().GetComponentsInChildren<ScrollRect>(true).Single(s=>s.name=="DUI|scroll|scroll");
            var bar=scroll.verticalScrollbar;
            Assert.IsNotNull(bar);
            var track=bar.GetComponent<Image>();
            var handle=bar.handleRect.GetComponent<Image>();
            Assert.AreSame(handle,bar.targetGraphic);
            Assert.AreEqual(Scrollbar.Direction.BottomToTop,bar.direction);
            Assert.AreEqual(ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport,scroll.verticalScrollbarVisibility);
            foreach(var image in new[]{track,handle})
            {
                Assert.IsNull(image.sprite);
                Assert.AreEqual(Image.Type.Simple,image.type);
                Assert.AreEqual(SdfPanelMaterials.ShaderPath,AssetDatabase.GetAssetPath(image.material.shader));
                Assert.IsTrue(image.raycastTarget);
            }
            Assert.IsTrue(track.material.IsKeywordEnabled(SdfPanelMaterials.RoundedKeyword));
            Assert.IsTrue(handle.material.IsKeywordEnabled(SdfPanelMaterials.CircularSurfaceKeyword));
        }

        [TestCase(true,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Udon)]
        public void StandaloneSymbolIconsRequireLiteralBuiltInNames(bool authoring,AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"" backend=""native"">
<icon id=""check"" name=""check"" mode=""procedural"" size=""24"" style=""width: 48; height: 24; icon-color: #abc""/>
<icon id=""plus"" name=""plus"" mode=""procedural-uv"" size=""18""/></view>";
            var opts=new AuiCompileOptions{AuthoringOnly=authoring,RuntimeTarget=target,ReadFile=_=>null,IconExists=_=>false};
            var r=AuiCompiler.Compile(fixture,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsTrue(AuiSdfStyle.IsSymbolIcon(r.Doc.FindById("check")));
            Assert.IsTrue(AuiSdfStyle.IsSymbolIcon(r.Doc.FindById("plus")));
            foreach(var invalid in new[]{
                fixture.Replace("name=\"check\"","name=\"unknown\""),
                fixture.Replace("name=\"check\"","name=\"{symbol}\""),
                fixture.Replace("mode=\"procedural\"","mode=\"unsupported\""),
                fixture.Replace("size=\"24\"","size=\"-1\"")})
                Assert.IsTrue(AuiCompiler.Compile(invalid,"Test.aui",opts).HasErrors,invalid);
        }

        [Test]
        public void ImportedStandaloneSymbolsUseTheirOwnMaterialTiers()
        {
            var root=Sample();
            Image Find(string id)=>root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|"+id+"|icon");
            var check=Find("symbolCheck");var plus=Find("symbolPlus");var close=Find("symbolClose");
            foreach(var image in new[]{check,plus,close})
            {
                Assert.AreEqual(SdfPanelMaterials.SymbolShaderPath,AssetDatabase.GetAssetPath(image.material.shader));
                Assert.IsNull(image.sprite);Assert.IsFalse(image.raycastTarget);
                Assert.IsFalse(ShaderUtil.ShaderHasError(image.material.shader));
            }
            Assert.IsFalse(check.material.IsKeywordEnabled(SdfPanelMaterials.SymbolUvKeyword));
            Assert.IsTrue(plus.material.IsKeywordEnabled(SdfPanelMaterials.SymbolUvKeyword));
            Assert.IsTrue(close.material.IsKeywordEnabled(SdfPanelMaterials.SymbolUvKeyword));
            Assert.AreNotSame(plus.material,close.material);
        }

        [Test]
        public void SymbolRecipesShareAcrossTintAndSizeWithoutPanelKeywords()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var painter=new SdfPanelMaterials("Symbols",preview:true);
                Image Paint(string symbol,Color color,Vector2 size,bool uv=false)
                {
                    var go=new GameObject(symbol,typeof(RectTransform),typeof(Image));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    var image=go.GetComponent<Image>();image.rectTransform.sizeDelta=size;
                    painter.PaintSymbol(image,symbol,color,uv);
                    return image;
                }
                var first=Paint("check",Color.red,new Vector2(18,18));
                var second=Paint("check",Color.green,new Vector2(40,20));
                Assert.AreSame(first.material,second.material);
                var fast=Paint("check",Color.blue,new Vector2(18,18),true);
                var fast2=Paint("check",Color.white,new Vector2(24,24),true);
                Assert.AreNotSame(first.material,fast.material);
                Assert.AreSame(fast.material,fast2.material);
                Assert.IsTrue(fast.material.IsKeywordEnabled(SdfPanelMaterials.SymbolUvKeyword));
                Assert.IsFalse(first.material.IsKeywordEnabled(SdfPanelMaterials.SymbolUvKeyword));
                Assert.AreEqual(Color.green,second.color);
                Assert.IsFalse(second.material.IsKeywordEnabled(SdfPanelMaterials.FlatKeyword));
                Assert.IsNull(second.sprite);Assert.IsFalse(second.preserveAspect);
                Assert.AreNotSame(first.material,Paint("chevron-down",Color.white,new Vector2(18,18)).material);
                foreach(var symbol in new[]{"chevron-up","chevron-left","chevron-right","plus","minus","close"})
                    Assert.IsNotNull(Paint(symbol,Color.white,new Vector2(18,18)).material);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);SdfPanelMaterials.PrunePreview();}
        }

        [TestCase(true,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Managed)]
        [TestCase(false,AuiRuntimeTarget.Udon)]
        public void ProceduralControlSymbolsAreBakeOnly(bool authoring,AuiRuntimeTarget target)
        {
            const string fixture=@"<view name=""Test"" id=""root"" width=""300"" height=""120"" backend=""native"">
<style>toggle { control-symbols: procedural; } select { control-symbols: procedural; }</style>
<toggle id=""enabled"" bind=""{enabled}"">Enabled</toggle>
<select id=""mode"" bind=""{mode}""><option id=""one"">One</option><option id=""two"">Two</option></select></view>";
            var source=authoring?fixture.Replace(" bind=\"{enabled}\""," checked=\"true\"").Replace(" bind=\"{mode}\""," value=\"1\""):fixture;
            var opts=new AuiCompileOptions{AuthoringOnly=authoring,RuntimeTarget=target,ReadFile=_=>null};
            var r=AuiCompiler.Compile(source,"Test.aui",opts);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var node=r.Doc.FindById("enabled");
            Assert.IsTrue(AuiSdfStyle.HasToggleParts(node,r.Styles[node.Index]));
            if(!authoring)
            {
                int e=r.Map.Elem(node,0);
                Assert.IsTrue((AuiLayoutTables.Build(r).Flags[e]&AuiLayoutTables.LF_TOGGLE_PARTS)!=0);
            }
            Assert.IsTrue(AuiCompiler.Compile(source.Replace("procedural; }","unknown; }"),"Test.aui",opts).HasErrors);
            Assert.IsTrue(AuiCompiler.Compile(source.Replace("</style>","toggle:hover { control-symbols: legacy; }</style>"),"Test.aui",opts).HasErrors);
        }

        [Test]
        public void ImportedNativeControlsKeepFullQuadGeometryAndSharedMaterials()
        {
            var root=Sample();
            Image Part(string id,string role)=>root.GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUIPART|"+id+"|"+role);
            var sliders=root.GetComponentsInChildren<Slider>(true);
            var level=sliders.Single(s=>s.name=="DUI|level|slider");
            var disabled=sliders.Single(s=>s.name=="DUI|levelDisabled|slider");
            var progress=sliders.Single(s=>s.name=="DUI|meter|progress");
            foreach(var image in new[]{Part("level","track"),Part("level","fill"),Part("level","handle"),
                Part("monitor","checkbox"),Part("mode","template"),Part("mode","item"),Part("mode","check"),Part("meter","fill")})
            {
                Assert.IsNull(image.sprite,image.name);Assert.AreEqual(Image.Type.Simple,image.type,image.name);
                Assert.AreEqual(SdfPanelMaterials.ShaderPath,AssetDatabase.GetAssetPath(image.material.shader),image.name);
            }
            Assert.AreSame(Part("level","track").material,Part("levelDisabled","track").material);
            Assert.AreSame(Part("level","handle").material,Part("levelDisabled","handle").material);
            Assert.AreSame(Part("level","fill").rectTransform,level.fillRect);
            Assert.AreSame(Part("level","handle"),level.targetGraphic);
            Assert.IsFalse(disabled.interactable);Assert.AreEqual(62,level.value);
            Assert.IsFalse(progress.interactable);Assert.IsNull(progress.handleRect);
            Assert.AreEqual(.74f,progress.normalizedValue,.001f);
            Assert.IsFalse(Part("meter","fill").raycastTarget);
            Assert.IsFalse(Part("monitor","mark").raycastTarget);
            foreach(var image in new[]{Part("monitor","mark"),Part("mode","symbol")})
            {
                Assert.IsNull(image.sprite);
                Assert.AreEqual(SdfPanelMaterials.SymbolShaderPath,AssetDatabase.GetAssetPath(image.material.shader));
                Assert.IsFalse(image.raycastTarget);
                Assert.IsFalse(ShaderUtil.ShaderHasError(image.material.shader));
            }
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
                Assert.IsTrue(item.material.IsKeywordEnabled(SdfPanelMaterials.CircularSurfaceKeyword));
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
                Assert.IsTrue(shadow.material.IsKeywordEnabled(SdfPanelMaterials.ShadowKeyword),"Cubic exterior uses the general shadow-only tier.");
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
        [TestCase("item1",true)]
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
                full.DisableKeyword(SdfPanelMaterials.CircularKeyword);
                full.DisableKeyword(SdfPanelMaterials.CircularSurfaceKeyword);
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
                foreach(var keyword in new[]{SdfPanelMaterials.FlatKeyword,SdfPanelMaterials.RoundedKeyword,SdfPanelMaterials.CircularSurfaceKeyword})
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

        [TestCase(false)]
        [TestCase(true)]
        public void MorphPixelsFollowIntermediateGeometryWithCanvasColorMode(bool rawWeights)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null||
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Requires graphics-enabled built-in Unity.");
            var source=Sample().GetComponentsInChildren<Image>(true).Single(i=>i.name=="DUI|morphSmall|button");
            var scene=EditorSceneManager.NewPreviewScene();
            var prior=RenderTexture.active;
            var target=RenderTexture.GetTemporary(400,200,24,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(400,200,TextureFormat.RGBA32,false);
            Material morph=null,reference=null;
            try
            {
                var go=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
                canvas.vertexColorAlwaysGammaSpace=rawWeights;
                var rect=(RectTransform)go.transform;rect.sizeDelta=new Vector2(200,100);rect.localScale=Vector3.one*.001f;
                var panel=new GameObject("Morph",typeof(RectTransform),typeof(Image),typeof(CanvasGroup));
                panel.transform.SetParent(rect,false);
                var image=panel.GetComponent<Image>();image.rectTransform.sizeDelta=new Vector2(160,60);
                var group=panel.GetComponent<CanvasGroup>();
                morph=new Material(source.material);
                morph.SetFloat("_MorphRawWeights",rawWeights?1:0);
                reference=new Material(source.material);
                reference.DisableKeyword(SdfPanelMaterials.CircularMorphKeyword);
                reference.DisableKeyword(SdfPanelMaterials.MorphKeyword);
                reference.EnableKeyword(SdfPanelMaterials.CircularKeyword);
                var camGo=new GameObject("Camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo,scene);
                var camera=camGo.GetComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.aspect=2;
                camera.orthographicSize=.05f;camera.transform.position=new Vector3(0,0,-1);
                camera.nearClipPlane=.01f;camera.farClipPlane=3;camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.clear;camera.targetTexture=target;canvas.worldCamera=camera;
                Color32[] Capture()
                {
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,400,200),0,0);pixels.Apply();return pixels.GetPixels32();
                }
                foreach(var value in new[]{new Color(0,0,.5f,1),new Color(.5f,1f/3,0,1),new Color(1,1,1,1)})
                {
                    image.material=morph;image.color=value;group.alpha=1;
                    var actual=Capture();
                    Assert.Greater(actual[100*400+200].a,200);
                    var weight=(Color)(Color32)value;
                    reference.SetVector("_Radii",Vector4.Lerp(morph.GetVector("_Radii"),morph.GetVector("_MorphRadii"),weight.r));
                    var w=morph.GetVector("_MorphWidths");
                    reference.SetVector("_BorderWidths",new Vector4(Mathf.Lerp(w.x,w.y,weight.g),Mathf.Lerp(w.z,w.w,weight.b),0,0));
                    image.material=reference;image.color=Color.white;
                    var expected=Capture();
                    // The default linear Canvas may quantize before gamma decoding.
                    // Allow small coverage/color rounding, not a wrong intermediate shape.
                    double error=0;
                    for(int k=0;k<actual.Length;k++)
                    {
                        var a=actual[k];var b=expected[k];
                        error+=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)+Math.Abs(a.a-b.a);
                    }
                    Assert.Less(error/(actual.Length*4),.5,"Morph and static geometry disagree");
                    image.material=morph;image.color=value;group.alpha=.5f;
                    var faded=Capture();
                    Assert.AreEqual(actual[100*400+200].a*.5f,faded[100*400+200].a,3f);
                }
                Assert.AreEqual(new Vector4(2,6,2,6),source.material.GetVector("_Radii"));
                Assert.AreEqual(new Vector4(18,22,18,22),source.material.GetVector("_MorphRadii"));
            }
            finally
            {
                RenderTexture.active=prior;EditorSceneManager.ClosePreviewScene(scene);
                if(morph!=null)UnityEngine.Object.DestroyImmediate(morph);
                if(reference!=null)UnityEngine.Object.DestroyImmediate(reference);
                UnityEngine.Object.DestroyImmediate(pixels);RenderTexture.ReleaseTemporary(target);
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
