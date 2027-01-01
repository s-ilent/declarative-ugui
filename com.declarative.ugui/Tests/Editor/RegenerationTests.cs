// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using DeclarativeUGUI.Editor;
using Armagan.AUI.Core;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DeclarativeUGUI.Tests
{
    // Real editor tests. No mocked Unity classes. Install TMP Essential Resources before running.
    public sealed class RegenerationTests
    {
        string folder,path;
        GameObject canvasGo, instance;
        string Source(string middle,bool remove=false)=>@"<view name=""Regen"" id=""root"" width=""400"" height=""180"" style=""gap: 6; padding: 8""><panel id=""row"" style=""flex-direction: row; gap: 4; height: 40; align: stretch""><button id=""first"" style=""width: 60"">First</button>"+middle+@"<text id=""grow"" style=""grow: 1; min-width: 20"">Growing region</text>"+(remove?"":@"<button id=""last"" keep=""control"" style=""width: 60"">Last</button>")+@"</panel></view>";
        [SetUp] public void Setup()
        {
            Assert.That(TMP_Settings.defaultFontAsset,Is.Not.Null,"Import TMP Essential Resources first.");
            folder="Assets/DUI-Test-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            path=folder+"/Regen.aui";
        }
        [TearDown] public void Cleanup()
        {
            if(canvasGo!=null)Object.DestroyImmediate(canvasGo);if(instance!=null)Object.DestroyImmediate(instance);
            if(!string.IsNullOrEmpty(folder))AssetDatabase.DeleteAsset(folder);
        }
        void Write(string text){File.WriteAllText(path,text);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);}
        static GameObject Find(GameObject root,string id)=>root.GetComponentsInChildren<RectTransform>(true).Select(t=>t.gameObject).Single(g=>g.name.StartsWith("DUI|"+id+"|",StringComparison.Ordinal));
        static long LocalId(Object obj){Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string _,out long id));return id;}
        Canvas MakeCanvas()
        {
            canvasGo=new GameObject("Test Canvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var c=canvasGo.GetComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;return c;
        }
        [Test]
        public void HiddenScrollAndPlainPanelsKeepNativeFlowWithoutUnusedChrome()
        {
            const string markup=@"<view name=""Regen"" id=""root"" width=""400"" height=""320"" style=""align: stretch""><panel id=""plain"" style=""height: 40""><text id=""caption"">Caption</text></panel><scroll id=""list"" scrollbar=""hidden"" style=""height: 180; align: stretch""><panel id=""item"" style=""height: 300""><button id=""action"">Action</button></panel></scroll></view>";
            Write(markup);
            var canvas=MakeCanvas();
            var root=PrefabAuthoring.ApplyToCanvas(path,canvas);
            var plain=Find(root,"plain");
            var action=Find(root,"action").GetComponent<Button>();
            var scroll=Find(root,"list").GetComponent<ScrollRect>();
            var content=scroll.content;
            Assert.IsNull(plain.GetComponent<Image>());
            Assert.IsNotNull(plain.GetComponent<VerticalLayoutGroup>());
            Assert.IsNotNull(action.targetGraphic);
            Assert.IsTrue(scroll.GetComponent<Image>().raycastTarget);
            Assert.IsNull(scroll.verticalScrollbar);
            Assert.IsEmpty(scroll.GetComponentsInChildren<Scrollbar>(true));
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)root.transform);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(content.rect.height,scroll.viewport.rect.height);
            scroll.verticalNormalizedPosition=0;
            Assert.AreEqual(0,scroll.verticalNormalizedPosition,.01f);
            Write(markup.Replace("scrollbar=\"hidden\"","scrollbar=\"auto\"").Replace("height: 40","height: 40; background: #336699"));
            Assert.AreSame(root,PrefabAuthoring.ApplyToCanvas(path,canvas));
            var bar=scroll.verticalScrollbar;
            var image=plain.GetComponent<Image>();
            Assert.IsNotNull(bar);Assert.IsNotNull(bar.handleRect);Assert.IsNotNull(image);
            Assert.AreSame(content,scroll.content);
            Assert.AreSame(action,Find(root,"action").GetComponent<Button>());
            Write(markup);PrefabAuthoring.ApplyToCanvas(path,canvas);
            Assert.IsNull(scroll.verticalScrollbar);Assert.IsFalse(bar.gameObject.activeSelf);
            Assert.AreSame(image,plain.GetComponent<Image>(),"Scene references survive intentional visual changes.");
            Assert.AreEqual(0,image.color.a,.001f);
            Write(markup.Replace("scrollbar=\"hidden\"","scrollbar=\"auto\""));
            PrefabAuthoring.ApplyToCanvas(path,canvas);
            Assert.AreSame(bar,scroll.verticalScrollbar);
            Assert.AreSame(content,scroll.content);
        }

        [Test]
        public void MeasuredWidthTextReflowsInsideScrollAndRegeneratesWithoutReplacingControls()
        {
            const string markup=@"<view name=""Regen"" id=""root"" width=""400"" height=""320"" style=""align: stretch""><scroll id=""scroll"" style=""height: 250; padding: 8; align: center; gap: 6"" scrollbar=""hidden""><text id=""copy"" wrap=""true"" style=""width: 75%; margin: 2 0 6; font-size: 18"">Short text.</text><button id=""next"" style=""width: 90; height: 36"">Next</button></scroll></view>";
            Write(markup);
            var canvas=MakeCanvas();
            var root=PrefabAuthoring.ApplyToCanvas(path,canvas);
            var label=Find(root,"copy").GetComponent<TextMeshProUGUI>();
            var next=Find(root,"next");
            var scroll=Find(root,"scroll").GetComponent<ScrollRect>();
            var content=scroll.content;
            var slot=(RectTransform)label.transform.parent;
            var leading=slot.GetChild(0);
            var trailing=slot.GetChild(2);
            var item=label.GetComponent<LayoutElement>();
            Assert.IsFalse(item.ignoreLayout);
            Assert.AreEqual(-1,item.preferredHeight);
            void Rebuild()
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            }
            Rebuild();
            float shortHeight=label.rectTransform.rect.height;
            Assert.AreEqual((content.rect.width-16)*.75f,label.rectTransform.rect.width,.1f);
            label.text=string.Join(" ",Enumerable.Repeat("A longer passage of readable text.",24));
            Rebuild();
            Assert.Greater(label.rectTransform.rect.height,shortHeight);
            Assert.AreEqual(label.rectTransform.rect.height+8,slot.rect.height,.1f);
            Assert.Greater(content.rect.height,scroll.viewport.rect.height);
            Assert.AreEqual(leading.GetComponent<LayoutElement>().flexibleWidth,.125f,.001f);
            Assert.AreEqual(trailing.GetComponent<LayoutElement>().flexibleWidth,.125f,.001f);
            var wideHeight=label.rectTransform.rect.height;
            var viewport=scroll.viewport;
            viewport.offsetMax=new Vector2(-120,viewport.offsetMax.y);
            Rebuild();
            Assert.AreEqual((content.rect.width-16)*.75f,label.rectTransform.rect.width,.1f);
            Assert.Greater(label.rectTransform.rect.height,wideHeight);
            Write(markup.Replace("width: 75%","width: 75%; height: 80"));
            Assert.AreSame(root,PrefabAuthoring.ApplyToCanvas(path,canvas));
            Assert.AreSame(label,Find(root,"copy").GetComponent<TextMeshProUGUI>());
            Assert.AreSame(next,Find(root,"next"));
            Assert.AreSame(slot,label.transform.parent);
            Assert.AreEqual(1,slot.childCount);
            Assert.IsTrue(item.ignoreLayout);
            Write(markup);
            PrefabAuthoring.ApplyToCanvas(path,canvas);
            Assert.AreSame(slot,label.transform.parent);
            Assert.AreEqual(3,slot.childCount);
            Assert.IsFalse(item.ignoreLayout);
            Assert.AreEqual(-1,item.preferredHeight);
        }

        [Test]
        public void SpaceBetweenRegenerationRetainsControlsAndRemovesObsoleteGaps()
        {
            const string markup=@"<view name=""Regen"" id=""root"" width=""400"" height=""180""><panel id=""row"" style=""flex-direction: row; width: 300; height: 40; justify: space-between; gap: 10""><button id=""first"" style=""width: 50"">First</button><button id=""middle"" hidden=""true"" style=""width: 60"">Middle</button><button id=""last"" style=""width: 70"">Last</button><panel id=""overlay"" style=""position: absolute; left: 0; top: 0; width: 5; height: 5""/></panel></view>";
            Write(markup);
            var canvas=MakeCanvas();
            var root=PrefabAuthoring.ApplyToCanvas(path,canvas);
            var first=Find(root,"first");var last=Find(root,"last");
            var row=(RectTransform)Find(root,"row").transform;
            LayoutElement Gap(string id)=>row.GetComponentsInChildren<LayoutElement>(true).Single(x=>x.name=="DUIPART|"+id+"|between-gap");
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            var lastGap=Gap("last");
            Assert.IsFalse(Gap("first").gameObject.activeSelf);Assert.IsFalse(Gap("middle").gameObject.activeSelf);
            Assert.AreEqual(180,((RectTransform)lastGap.transform).rect.width,.05f);
            Write(markup.Replace(@" hidden=""true""",""));
            Assert.AreSame(root,PrefabAuthoring.ApplyToCanvas(path,canvas));
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            Assert.AreSame(lastGap,Gap("last"));
            Assert.AreEqual(60,((RectTransform)Gap("middle").transform).rect.width,.05f);
            Assert.AreEqual(60,((RectTransform)lastGap.transform).rect.width,.05f);
            Write(markup.Replace("justify: space-between","justify: start"));
            PrefabAuthoring.ApplyToCanvas(path,canvas);
            Assert.AreSame(first,Find(root,"first"));Assert.AreSame(last,Find(root,"last"));
            Assert.IsFalse(row.GetComponentsInChildren<LayoutElement>(true).Any(x=>x.name.EndsWith("|between-gap")));
            Assert.AreEqual(10,row.GetComponent<HorizontalLayoutGroup>().spacing);
        }

        [Test]
        public void ReferencedRectTransformAssetsImportAsNestedControls()
        {
            var source=new GameObject("StatusChip",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try{Assert.NotNull(PrefabUtility.SaveAsPrefabAsset(source,folder+"/StatusChip.prefab"));}
            finally{Object.DestroyImmediate(source);}
            Write(@"<view name=""Test"" id=""root""><prefab id=""status"" src=""StatusChip.prefab"" style=""width: 54; height: 32""/></view>");
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
            Assert.NotNull(Find(root,"status").GetComponentInChildren<Button>(true));
            var sourcePath=folder+"/Component.aui";
            File.WriteAllText(sourcePath,@"<view name=""Component"" id=""component"" width=""54"" height=""32""><button id=""control"">Ready</button></view>");
            AssetDatabase.ImportAsset(sourcePath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ViewImporter)AssetImporter.GetAtPath(sourcePath);
            importer.output=ViewOutput.Component;importer.SaveAndReimport();
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath).transform is RectTransform);
            Write(@"<view name=""Test"" id=""root""><prefab id=""status"" src=""Component.aui"" style=""width: 54; height: 32""/></view>");
            root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
            Assert.NotNull(Find(root,"status").GetComponentInChildren<Button>(true));
        }

        [Test]
        public void CombinedPresentationSampleImportsWithRealCanvasGroups()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            Assert.NotNull(package);
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides");
            foreach(var file in Directory.GetFiles(source,"*.auis"))File.Copy(file,Path.Combine(folder,Path.GetFileName(file)));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            path=folder+"/InteractiveGuide.aui";
            Write(File.ReadAllText(Path.Combine(source,"InteractiveGuide.aui")));
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
            var info=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single();
            Assert.IsFalse(info.hasErrors);
            Assert.NotNull(Find(root,"controls_art").GetComponent<CanvasGroup>());
            AssertProcedural(root,"sheet","titleArt","controls_art","controls_shine","controls_index");
            Assert.IsTrue(root.GetComponentsInChildren<CanvasGroup>(true).Length>1);
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
        }

        [TestCase("above",.5f,1f,.5f,0f,0f,8f)]
        [TestCase("below",.5f,0f,.5f,1f,0f,-8f)]
        [TestCase("left",0f,.5f,1f,.5f,-8f,0f)]
        [TestCase("right",1f,.5f,0f,.5f,8f,0f)]
        public void TooltipUsesRelativeAnchorsAndNativeStateClips(string side,float ax,float ay,float px,float py,float x,float y)
        {
            Write(@"<view name=""Test"" id=""root"" width=""400"" height=""300""><button id=""owner"" animate=""true"" style=""width: 100; height: 40; transition: all 120ms linear; background: #334F70""><text id=""caption"">Info</text><panel id=""tip"" tooltip-side=""SIDE"" tooltip-gap=""8"" style=""width: 180; height: 60; padding: 8; background: #E6EEF6""><text id=""message"" wrap=""true"">Context</text></panel></button></view>".Replace("SIDE",side));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var owner=Find(instance,"owner");var tip=Find(instance,"tip");
            var rect=(RectTransform)tip.transform;var group=tip.GetComponent<CanvasGroup>();
            Assert.NotNull(group);
            Assert.AreEqual(owner.transform,rect.parent);
            Assert.AreEqual(new Vector2(ax,ay),rect.anchorMin);Assert.AreEqual(rect.anchorMin,rect.anchorMax);
            Assert.AreEqual(new Vector2(px,py),rect.pivot);Assert.AreEqual(new Vector2(x,y),rect.anchoredPosition);
            Assert.AreEqual(new Vector2(180,60),rect.sizeDelta);
            Assert.IsTrue(tip.GetComponent<LayoutElement>().ignoreLayout);
            Assert.IsFalse(group.interactable);Assert.IsFalse(group.blocksRaycasts);Assert.AreEqual(0,group.alpha);
            var clips=owner.GetComponent<Animator>().runtimeAnimatorController.animationClips;
            Assert.AreEqual(5,clips.Length);
            foreach(var state in new[]{"hover","selected","pressed","disabled","normal"})
            {
                clips.Single(c=>c.name=="motion-owner-clip-"+state).SampleAnimation(owner,0);
                Assert.AreEqual(state=="hover"||state=="selected"?1:0,group.alpha,.001f,state);
                Assert.IsFalse(group.blocksRaycasts);
            }
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
        }

        [TestCase("dialog","anchor: center",.6f)]
        [TestCase("popup","position: absolute; right: 12; top: 64",0f)]
        public void NativeOverlayImportsRealRaycastShieldAndFades(string mode,string geometry,float dim)
        {
            Write(@"<view name=""Test"" id=""root"" width=""400"" height=""300""><panel id=""body"" style=""height: 80""><button id=""open"" open-modal=""help"">Open</button></panel><modal id=""help"" enabled=""false"" dismissable=""true"" modal-duration=""0.2"" modal-presentation=""MODE"" style=""GEOMETRY; width: 240; height: 160; padding: 8; background: #334F70""><text id=""message"">Help</text><button id=""close"" close-modal=""help"">Close</button></modal></view>".Replace("MODE",mode).Replace("GEOMETRY",geometry));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var dialog=Find(instance,"help").GetComponent<CanvasGroup>();
            var body=Find(instance,"body").GetComponent<CanvasGroup>();
            var root=dialog.transform.parent.gameObject;
            var shield=root.transform.Find("DUIPART|help|backdrop").GetComponent<CanvasGroup>();
            var open=Find(instance,"open").GetComponent<Button>();
            var close=Find(instance,"close").GetComponent<Button>();
            var animator=root.GetComponent<Animator>();Assert.NotNull(animator);
            Assert.AreEqual(animator,open.onClick.GetPersistentTarget(0));
            Assert.AreEqual(animator,close.onClick.GetPersistentTarget(0));
            Assert.AreEqual(animator,shield.GetComponent<Button>().onClick.GetPersistentTarget(0));
            Assert.AreEqual(dim,shield.GetComponent<Image>().color.a,.001f);
            Assert.IsTrue(shield.GetComponent<Image>().raycastTarget);
            Assert.IsTrue(dialog.GetComponent<Image>().raycastTarget);
            Assert.AreEqual(root.transform.childCount-1,dialog.transform.GetSiblingIndex());
            Assert.IsTrue(dialog.GetComponent<LayoutElement>().ignoreLayout);
            var rect=(RectTransform)dialog.transform;
            Assert.AreEqual(new Vector2(240,160),rect.sizeDelta);
            Assert.AreEqual(mode=="popup"?new Vector2(1,1):new Vector2(.5f,.5f),rect.anchorMin);
            Assert.IsFalse(dialog.gameObject.activeSelf);Assert.IsFalse(shield.gameObject.activeSelf);
            Assert.IsTrue(body.interactable);Assert.IsTrue(body.blocksRaycasts);
            var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            var opening=clips.Single(c=>c.name=="modal-help-clip-opening");
            var closing=clips.Single(c=>c.name=="modal-help-clip-closing");
            opening.SampleAnimation(root,.1f);
            Assert.IsTrue(dialog.gameObject.activeSelf);Assert.IsTrue(shield.gameObject.activeSelf);
            Assert.AreEqual(.5f,dialog.alpha,.02f);
            Assert.IsFalse(dialog.interactable);Assert.IsTrue(shield.blocksRaycasts);
            Assert.IsFalse(body.interactable);Assert.IsFalse(body.blocksRaycasts);
            opening.SampleAnimation(root,opening.length);
            Assert.IsTrue(dialog.interactable);Assert.IsTrue(shield.interactable);
            closing.SampleAnimation(root,.1f);
            Assert.IsTrue(shield.blocksRaycasts);Assert.IsFalse(body.blocksRaycasts);
            closing.SampleAnimation(root,closing.length);
            Assert.IsFalse(dialog.gameObject.activeSelf);Assert.IsFalse(shield.gameObject.activeSelf);
            Assert.IsTrue(body.interactable);Assert.IsTrue(body.blocksRaycasts);
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
        }

        [TestCase("crossfade",.5f,.5f)]
        [TestCase("sequential",0f,0f)]
        public void NativePageGroupBakesInteractionGatedTransitions(string mode,float outgoing,float incoming)
        {
            Write("<view name=\"Regen\" id=\"root\" width=\"400\" height=\"300\"><panel id=\"host\" style=\"width: 360; height: 260; gap: 8; align: stretch\"><tabs id=\"nav\" for=\"guide\" style=\"flex-direction: row; height: 40\"><tab id=\"tab_b\" page=\"b\">B</tab><tab id=\"tab_a\" page=\"a\">A</tab></tabs><pages id=\"guide\" mode=\""+mode+"\" default=\"b\" page-duration=\"0.2\" style=\"height: 200\"><page id=\"a\"><text id=\"alpha\">Alpha</text></page><page id=\"b\"><text id=\"beta\">Beta</text></page></pages></panel></view>");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.NotNull(asset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var host=Find(instance,"host");var animator=host.GetComponent<Animator>();
            Assert.NotNull(animator);
            var controller=(UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController;
            Assert.AreEqual(4,controller.layers[0].stateMachine.states.Length);
            Assert.AreEqual("pages-guide-state-show-b",controller.layers[0].stateMachine.defaultState.name);
            var a=Find(instance,"a").GetComponent<CanvasGroup>();var b=Find(instance,"b").GetComponent<CanvasGroup>();
            var tabA=Find(instance,"tab_a").GetComponent<Button>();var tabB=Find(instance,"tab_b").GetComponent<Button>();
            var strip=Find(instance,"nav").GetComponent<CanvasGroup>();
            Assert.IsFalse(a.gameObject.activeSelf);Assert.IsTrue(b.gameObject.activeSelf);
            Assert.IsTrue(tabA.interactable);Assert.IsFalse(tabB.interactable);
            Assert.AreEqual(animator,tabA.onClick.GetPersistentTarget(0));Assert.AreEqual("SetTrigger",tabA.onClick.GetPersistentMethodName(0));
            var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c=>c.name=="pages-guide-clip-b~a");
            clip.SampleAnimation(host,.1f);
            Assert.IsTrue(a.gameObject.activeSelf);Assert.IsTrue(b.gameObject.activeSelf);
            Assert.AreEqual(outgoing,b.alpha,.02f);Assert.AreEqual(incoming,a.alpha,.02f);
            Assert.IsFalse(a.blocksRaycasts);Assert.IsFalse(b.blocksRaycasts);Assert.IsFalse(strip.blocksRaycasts);
            Assert.IsFalse(tabA.interactable);Assert.IsFalse(tabB.interactable);
            clip.SampleAnimation(host,clip.length);
            Assert.IsTrue(a.gameObject.activeSelf);Assert.IsFalse(b.gameObject.activeSelf);
            Assert.AreEqual(1,a.alpha,.001f);Assert.IsTrue(a.interactable);Assert.IsTrue(a.blocksRaycasts);
            Assert.IsTrue(strip.blocksRaycasts);Assert.IsFalse(tabA.interactable);Assert.IsTrue(tabB.interactable);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)host.transform);
            Assert.AreEqual(((RectTransform)Find(instance,"guide").transform).rect.size,((RectTransform)a.transform).rect.size);
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
        }

        [Test]
        public void BakedRichTextMeasuresFormattingAndExplicitBreaks()
        {
            const string markup=@"<view name=""Regen"" id=""root"" backend=""baked"" width=""300"" height=""280"" style=""gap: 8; padding: 8""><text id=""plain"" style=""font-size: 14; width: 200"">Heading Body</text><text id=""rich"" rich=""true"" wrap=""true"" valign=""top"" style=""font-size: 14; width: 200"">&lt;size=36&gt;Heading&lt;/size&gt;&lt;br&gt;Body</text></view>";
            Write(markup);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.NotNull(asset);
            var rich=Find(asset,"rich").GetComponent<TextMeshProUGUI>();
            var plain=Find(asset,"plain").GetComponent<TextMeshProUGUI>();
            Assert.IsTrue(rich.richText);
            Assert.IsFalse(plain.richText);
            Assert.AreEqual(TextAlignmentOptions.TopLeft,rich.alignment);
            Assert.Greater(rich.rectTransform.sizeDelta.y,plain.rectTransform.sizeDelta.y+10);
            var measured=rich.GetPreferredValues(rich.text,200,Mathf.Infinity);
            Assert.GreaterOrEqual(rich.rectTransform.sizeDelta.y,measured.y-.5f);
        }

        [TestCase("native")]
        [TestCase("baked")]
        public void InlineSpriteAssetIsBoundAndRenderedAsSprite(string backend)
        {
            var sprites=TMP_Settings.defaultSpriteAsset;
            if(sprites==null || sprites.spriteCharacterTable.Count==0)
                Assert.Ignore("Configure a TMP default sprite asset (TMP Essential Resources).");
            string spritePath=folder+"/Inline.asset";
            Assert.IsTrue(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(sprites),spritePath));
            var local=AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(spritePath);
            Write("<view name=\"Regen\" id=\"root\" backend=\""+backend+"\"><text id=\"body\" rich=\"true\" sprite-asset=\"Inline.asset\" style=\"width: 200; font-size: 20\">A &lt;sprite index=0&gt; B</text></view>");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.NotNull(asset);
            var label=Find(asset,"body").GetComponent<TextMeshProUGUI>();
            Assert.AreEqual(local,label.spriteAsset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            label=Find(instance,"body").GetComponent<TextMeshProUGUI>();
            Canvas.ForceUpdateCanvases();
            label.ForceMeshUpdate(true,true);
            Assert.IsTrue(label.textInfo.characterInfo.Take(label.textInfo.characterCount).Any(c=>c.elementType==TMP_TextElementType.Sprite));
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
        }

        [Test]
        public void RichGuideImportsAsSinglePrefabWithFormattedLabels()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            Assert.NotNull(package);
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides");
            path=folder+"/RichGuide.aui";
            Write(File.ReadAllText(Path.Combine(source,"RichGuide.aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.NotNull(asset);
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
            Assert.AreEqual(1,Find(asset,"intro").GetComponentsInChildren<TextMeshProUGUI>(true).Length);
            Assert.IsTrue(Find(asset,"intro").GetComponent<TextMeshProUGUI>().richText);
            Assert.AreEqual(TextAlignmentOptions.TopLeft,Find(asset,"intro").GetComponent<TextMeshProUGUI>().alignment);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var canvas=(RectTransform)instance.GetComponentInChildren<Canvas>().transform;
            Assert.AreEqual(new Vector2(640,480),canvas.rect.size);
            var panel=(RectTransform)canvas.GetChild(0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            var intro=Find(instance,"intro").GetComponent<TextMeshProUGUI>();
            Assert.Greater(intro.rectTransform.rect.width,400);
            Assert.Greater(intro.rectTransform.rect.height,25);
        }

        [Test] public void SceneInsertReorderResizeDeleteAndKeepUserComponents()
        {
            Write(Source(""));var canvas=MakeCanvas();var root=PrefabAuthoring.ApplyToCanvas(path,canvas);
            var first=Find(root,"first").GetComponent<Button>();var last=Find(root,"last").GetComponent<Button>();var grow=Find(root,"grow").GetComponent<RectTransform>();
            var oldWidth=grow.rect.width;Assert.Greater(oldWidth,20);
            UnityEventTools.AddBoolPersistentListener(first.onClick,last.gameObject.SetActive,true);
            last.interactable=false;var manual=last.gameObject.AddComponent<CanvasGroup>();manual.alpha=.42f;
            var child=new GameObject("Hand-authored decoration",typeof(RectTransform));child.transform.SetParent(last.transform,false);
            Write(Source(@"<button id=""inserted"" style=""width: 50"">New</button>"));
            var updated=PrefabAuthoring.ApplyToCanvas(path,canvas);
            Assert.AreSame(root,updated);Assert.AreSame(first,Find(root,"first").GetComponent<Button>());Assert.AreSame(last,Find(root,"last").GetComponent<Button>());
            Assert.AreEqual(last.gameObject,first.onClick.GetPersistentTarget(0));Assert.IsFalse(last.interactable);Assert.AreSame(manual,last.GetComponent<CanvasGroup>());Assert.AreEqual(.42f,manual.alpha);Assert.AreEqual(last.transform,child.transform.parent);
            Assert.AreEqual(1,Find(root,"inserted").transform.GetSiblingIndex());Assert.AreSame(grow,Find(root,"grow").transform);
            Assert.Less(grow.rect.width,oldWidth);
            ((RectTransform)root.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,550);LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)root.transform);
            Assert.Greater(grow.rect.width,oldWidth);
            Write(Source("",true));Assert.Throws<InvalidOperationException>(()=>PrefabAuthoring.ApplyToCanvas(path,canvas),"Deletion must not discard a manual component/child.");
            Assert.IsNotNull(last);Assert.IsNotNull(child);
        }
        [TestCase(0)] // Direct scene authoring
        [TestCase(1)] // Reusable component under an existing Canvas
        [TestCase(2)] // Standalone prefab, dragged into scene root
        public void WorldCanvasRendersActualImageAndTextPixels(int mode)
        {
            // Requires a graphics-enabled built-in-pipeline Unity Editor. It is not a headless test.
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Requires a graphics-enabled built-in render pipeline.");
            Write(@"<view name=""Regen"" id=""root"" width=""160"" height=""120"" style=""background: #FF0000; padding: 10""><button id=""first"" style=""width: 100; height: 40; background: #00FF00; color: #FFFFFF; font-size: 24"">TEST</button></view>");
            var asset=ImportAs(mode==2?ViewOutput.WorldCanvas:ViewOutput.Component);
            if(mode!=2)Assert.IsNull(asset.GetComponent<Canvas>(),"Reusable panel intentionally has no Canvas.");
            Canvas canvas;
            if(mode==2)
            {
                var standalone=asset;
                canvasGo=(GameObject)PrefabUtility.InstantiatePrefab(standalone);
                canvasGo.transform.SetPositionAndRotation(new Vector3(300,300,300),Quaternion.identity);
                canvas=canvasGo.GetComponentInChildren<Canvas>();
                Assert.IsNotNull(canvas);
                Assert.AreEqual(RenderMode.WorldSpace,canvas.renderMode);
                Assert.AreEqual(Vector3.one*.001f,canvas.transform.localScale);
                Assert.IsNull(canvasGo.transform.parent);
                Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>());
                instance=canvas.transform.GetChild(0).gameObject;
            }
            else
            {
                canvas=PrefabAuthoring.CreateWorldCanvas(new Vector2(160,120),new Vector3(300,300,300),Quaternion.identity);
                canvasGo=canvas.gameObject;
                instance=mode==1?PrefabAuthoring.PlacePrefabOnCanvas(asset,canvas):PrefabAuthoring.ApplyToCanvas(path,canvas);
            }
            var rect=(RectTransform)instance.transform;
            Assert.AreEqual(canvas.transform,rect.parent);
            Assert.AreEqual(Vector3.one,rect.localScale);
            Assert.AreEqual(Vector3.zero,rect.anchoredPosition3D);
            Assert.AreEqual(mode==1,PrefabUtility.IsAnyPrefabInstanceRoot(instance));
            var camGo=new GameObject("DUI Render Test Camera",typeof(Camera));
            var cam=camGo.GetComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=.1f;
            camGo.transform.position=canvas.transform.position-Vector3.forward;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.cullingMask=1;cam.nearClipPlane=.01f;cam.farClipPlane=2;
            canvas.worldCamera=cam;
            var rt=RenderTexture.GetTemporary(256,256,24,RenderTextureFormat.ARGB32);
            var old=RenderTexture.active;Texture2D read=null;
            try
            {
                cam.targetTexture=rt;
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Canvas.ForceUpdateCanvases();
                foreach(var tmp in instance.GetComponentsInChildren<TextMeshProUGUI>())tmp.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                foreach(var graphic in instance.GetComponentsInChildren<Graphic>())
                    Assert.AreEqual(canvas,graphic.canvas,"Generated graphic must register on its world Canvas: "+graphic.name);
                cam.Render();RenderTexture.active=rt;
                read=new Texture2D(256,256,TextureFormat.RGBA32,false);
                read.ReadPixels(new Rect(0,0,256,256),0,0);read.Apply();
                var pixels=read.GetPixels32();
                Assert.Greater(pixels.Count(c=>c.r>180 && c.g<50 && c.b<50),500,"Root background must be rendered.");
                Assert.Greater(pixels.Count(c=>c.g>180 && c.r<50 && c.b<50),100,"Button background must be rendered.");
                Assert.Greater(pixels.Count(c=>c.r>180 && c.g>180 && c.b>180),10,"TMP glyphs must be rendered.");
            }
            finally
            {
                RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
                if(read!=null)Object.DestroyImmediate(read);Object.DestroyImmediate(camGo);
            }
        }
        GameObject ImportAs(ViewOutput output)
        {
            var importer=(ViewImporter)AssetImporter.GetAtPath(path);
            if(importer.output!=output){importer.output=output;importer.SaveAndReimport();}
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        [TestCase(ViewOutput.WorldCanvas)]
        [TestCase(ViewOutput.Component)]
        public void ImportIsPrefabAndPreservesIdsAndInstanceOverrides(ViewOutput mode)
        {
            Write(Source(""));var asset=ImportAs(mode);
            Assert.NotNull(asset);Assert.AreEqual(path,AssetDatabase.GetAssetPath(asset));
            Assert.AreEqual(mode==ViewOutput.WorldCanvas,asset.GetComponentInChildren<Canvas>(true)!=null);
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any(),"Importer must never write sidecars.");
            long rootId=LocalId(asset),firstId=LocalId(Find(asset,"first")),buttonId=LocalId(Find(asset,"first").GetComponent<Button>()),lastId=LocalId(Find(asset,"last"));
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var first=Find(instance,"first").GetComponent<Button>();var last=Find(instance,"last");
            first.interactable=false;
            UnityEventTools.AddBoolPersistentListener(first.onClick,last.SetActive,true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(first);
            var extra=new GameObject("Manual decoration");extra.transform.SetParent(last.transform,false);
            Write(Source(@"<button id=""inserted"" style=""width: 50"">New</button>"));
            asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.AreEqual(rootId,LocalId(asset));Assert.AreEqual(firstId,LocalId(Find(asset,"first")));Assert.AreEqual(buttonId,LocalId(Find(asset,"first").GetComponent<Button>()));Assert.AreEqual(lastId,LocalId(Find(asset,"last")));
            Assert.AreEqual(1,Find(instance,"inserted").transform.GetSiblingIndex());
            var after=Find(instance,"first").GetComponent<Button>();Assert.IsFalse(after.interactable);
            Assert.AreEqual(Find(instance,"last"),after.onClick.GetPersistentTarget(0));Assert.AreEqual(Find(instance,"last").transform,extra.transform.parent);
            Write(Source(""));asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.AreEqual(firstId,LocalId(Find(asset,"first")));Assert.IsFalse(asset.GetComponentsInChildren<RectTransform>(true).Any(t=>t.name=="DUI|inserted|button"));
        }
        [TestCase("native")]
        [TestCase("baked")]
        public void CustomFontFacesAndMetrics(string backend)
        {
            // Two distinct local assets that share the known test font's atlas. No bundled font binaries.
            var regular=Object.Instantiate(TMP_Settings.defaultFontAsset);var bold=Object.Instantiate(TMP_Settings.defaultFontAsset);
            var regularPath=folder+"/Regular.asset";var boldPath=folder+"/Bold.asset";
            AssetDatabase.CreateAsset(regular,regularPath);AssetDatabase.CreateAsset(bold,boldPath);
            var text="<view name=\"Regen\" id=\"root\" width=\"400\" height=\"120\" backend=\""+backend+"\"><style>"+
                "@font-face { font-family: Interface; src: 'Regular.asset'; font-weight: 400; }"+
                "@font-face { font-family: Interface; src: 'Bold.asset'; font-weight: 700; }"+
                "view { font-family: Interface; } .title { font-weight: 700; letter-spacing: 2; line-spacing: 3; font-style: italic; }"+
                "</style><text id=\"body\">Body</text><text id=\"title\" class=\"title\">Headline</text></view>";
            Write(text);var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            var title=Find(asset,"title").GetComponent<TextMeshProUGUI>();
            Assert.AreEqual(regular,Find(asset,"body").GetComponent<TextMeshProUGUI>().font);
            Assert.AreEqual(bold,title.font);Assert.AreEqual(2,title.characterSpacing);Assert.AreEqual(3,title.lineSpacing);
            Assert.AreEqual(FontStyles.Italic,title.fontStyle);
            Assert.AreEqual((FontWeight)400,title.fontWeight,"Explicit physical face must not be emboldened again.");
            if(backend=="baked")Assert.Greater(((RectTransform)title.transform).sizeDelta.x,0);
        }
        [Test] public void ImportDiagnosticsRetainSeverityAndSourceLocation()
        {
            Write(@"<view name=""Regen"" id=""root""><style>.elsewhere { font-weight: 700; }</style><text id=""label"" class=""misspelled"">Literal label</text></view>");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var metadata=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single();
            Assert.IsFalse(metadata.hasErrors);
            Assert.IsFalse(metadata.diagnostics.Any(d=>d.code==AuiCodes.LiteralTextInTranslatedView || d.code==AuiCodes.UnusedClass || d.code==AuiCodes.BakeOnlyProperty));
            var warning=metadata.diagnostics.Single(d=>d.code==AuiCodes.UnknownClass);
            Assert.AreEqual(AuiSeverity.Warning,warning.severity);
            Assert.AreEqual(path,warning.file);
            Assert.Greater(warning.line,0);Assert.Greater(warning.column,0);
        }
        [Test] public void NativeOverlayAndSkinnedControlsUseRealUnityComponents()
        {
            // Import the actual shipped presentation fixture. New GUIDs avoid conflicts
            // with the same sample already installed through Package Manager.
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides");
            Directory.CreateDirectory(folder+"/01 Feature Guides");
            Directory.CreateDirectory(folder+"/03 Resources");
            File.Copy(Path.Combine(source,"../03 Resources/Guide.auis"),folder+"/03 Resources/Guide.auis");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            path=folder+"/01 Feature Guides/BasicGuide.aui";Write(File.ReadAllText(Path.Combine(source,"BasicGuide.aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var canvas=(RectTransform)instance.GetComponentInChildren<Canvas>().transform;
            var root=(RectTransform)canvas.GetChild(0);
            Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(root);Canvas.ForceUpdateCanvases();
            var sheet=(RectTransform)Find(instance,"sheet").transform;
            var menu=(RectTransform)Find(instance,"menu").transform;
            var detail=(RectTransform)Find(instance,"detail").transform;
            Assert.AreEqual(640,sheet.rect.width,.1f);Assert.AreEqual(380,sheet.rect.height,.1f);
            Assert.AreEqual(286,menu.rect.width,.1f);Assert.AreEqual(266,detail.rect.width,.1f);
            Assert.IsTrue(sheet.GetComponent<LayoutElement>().ignoreLayout);Assert.IsNotNull(sheet.GetComponent<RectMask2D>());
            Assert.Less(Find(instance,"watermark").transform.GetSiblingIndex(),menu.GetSiblingIndex());
            var first=Find(instance,"controls").GetComponent<Button>();
            var image=first.GetComponent<Image>();
            Assert.AreEqual(Selectable.Transition.ColorTint,first.transition);
            Assert.IsTrue(image.raycastTarget);Assert.IsFalse(Find(instance,"controls_caption").GetComponent<Graphic>().raycastTarget);
            AssertProcedural(instance,"sheet","watermark","titleArt","controls","menu","sectionBar");
            Assert.AreEqual(Color.white,first.colors.normalColor);
            Assert.AreNotEqual(first.colors.normalColor,first.colors.highlightedColor);
            Assert.AreNotEqual(first.colors.highlightedColor,first.colors.pressedColor);
            var back=Find(instance,"back").GetComponent<Button>();Assert.AreEqual(Selectable.Transition.ColorTint,back.transition);
            Assert.AreEqual(.12f,back.colors.fadeDuration,.001f);
            var nav=first.navigation;nav.mode=Navigation.Mode.None;first.navigation=nav;
            var es=new GameObject("DUI test EventSystem",typeof(UnityEngine.EventSystems.EventSystem));
            try
            {
                var e=new UnityEngine.EventSystems.PointerEventData(es.GetComponent<UnityEngine.EventSystems.EventSystem>());
                e.button=UnityEngine.EventSystems.PointerEventData.InputButton.Left;
                first.OnPointerEnter(e);Assert.AreEqual(first.colors.highlightedColor,image.canvasRenderer.GetColor());
                first.OnPointerDown(e);Assert.AreEqual(first.colors.pressedColor,image.canvasRenderer.GetColor());
                first.OnPointerUp(e);first.OnPointerExit(e);Assert.AreEqual(first.colors.normalColor,image.canvasRenderer.GetColor());
            }
            finally{Object.DestroyImmediate(es);}
            canvas.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,760);
            Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(root);Canvas.ForceUpdateCanvases();
            Assert.AreEqual(760,sheet.rect.width,.1f);Assert.AreEqual(286,menu.rect.width,.1f);Assert.AreEqual(386,detail.rect.width,.1f);
            Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any());
        }
        [Test] public void NativeMotionImportsRealSubassetsAndSamplesMultipleTargets()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides");
            File.Copy(Path.Combine(source,"MotionGuide.auis"),folder+"/MotionGuide.auis");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            path=folder+"/MotionGuide.aui";var markup=File.ReadAllText(Path.Combine(source,"MotionGuide.aui"));Write(markup);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.IsNotNull(asset);
            var sub=AssetDatabase.LoadAllAssetsAtPath(path);
            Assert.AreEqual(11,sub.OfType<UnityEditor.Animations.AnimatorController>().Count());
            Assert.AreEqual(55,sub.OfType<AnimationClip>().Count());
            Assert.IsFalse(Directory.GetFiles(folder).Any(f=>f.EndsWith(".prefab")||f.EndsWith(".controller")||f.EndsWith(".anim")));
            var original=Find(asset,"controls").GetComponent<Animator>().runtimeAnimatorController;
            long controllerId=LocalId(original);var hoverAsset=original.animationClips.Single(c=>c.name.EndsWith("-hover"));long hoverId=LocalId(hoverAsset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var go=Find(instance,"controls");var button=go.GetComponent<Button>();var animator=go.GetComponent<Animator>();
            var art=Find(instance,"controls_art");var shine=Find(instance,"controls_shine").GetComponent<CanvasGroup>();var caption=Find(instance,"controls_label").GetComponent<TextMeshProUGUI>();
            var image=art.GetComponent<Image>();
            AssertProcedural(instance,"sheet","titleArt","controls_art","controls_shine","controls_index");
            Assert.AreEqual(Selectable.Transition.Animation,button.transition);
            Assert.AreEqual(5,animator.runtimeAnimatorController.animationClips.Length);
            Assert.IsTrue(go.GetComponent<Image>().raycastTarget);Assert.IsFalse(image.raycastTarget);Assert.IsFalse(caption.raycastTarget);
            Assert.IsFalse(Find(instance,"service").GetComponent<Button>().interactable);
            var clips=animator.runtimeAnimatorController.animationClips;
            var normal=clips.Single(c=>c.name.EndsWith("-normal"));var hover=clips.Single(c=>c.name.EndsWith("-hover"));var press=clips.Single(c=>c.name.EndsWith("-pressed"));
            // Sample real generated clips and verify the authored procedural targets.
            Assert.IsFalse(AnimationUtility.GetAnimationClipSettings(hover).loopTime);
            Assert.IsTrue(clips.All(c=>AnimationUtility.GetObjectReferenceCurveBindings(c).All(b=>b.propertyName!="m_Sprite")));
            normal.SampleAnimation(go,0);Assert.IsNull(image.sprite);Assert.AreEqual(0,shine.alpha,.001f);
            hover.SampleAnimation(go,hover.length);Assert.IsNull(image.sprite);Assert.AreEqual(.09f,shine.alpha,.001f);Assert.AreEqual(1.025f,art.transform.localScale.x,.001f);Assert.AreEqual(Color.white,caption.color);
            press.SampleAnimation(go,press.length);Assert.AreEqual(.22f,shine.alpha,.001f);Assert.AreEqual(.97f,art.transform.localScale.x,.001f);
            normal.SampleAnimation(go,normal.length);Assert.AreEqual(0,shine.alpha,.001f);Assert.AreEqual(1,art.transform.localScale.x,.001f);
            // Stable subasset identifiers survive a markup edit elsewhere in the hierarchy.
            Write(markup.Replace("Quick reference manuals","Quick reference"));
            asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);var controller=Find(asset,"controls").GetComponent<Animator>().runtimeAnimatorController;
            Assert.AreEqual(controllerId,LocalId(controller));Assert.AreEqual(hoverId,LocalId(controller.animationClips.Single(c=>c.name.EndsWith("-hover"))));
        }
        [Test] public void SpriteSequenceAndSpriteSwapRemainIndependentOfProceduralGuide()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/03 Resources/Sprite Fixtures");
            foreach(var name in new[]{"Category01_0.png","Category01_1.png"})
            {
                var dest=Path.Combine(folder,name);File.Copy(Path.Combine(source,name),dest);
                File.WriteAllText(dest+".meta",System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(source,name)+".meta"),"(?m)^guid: [0-9a-f]+$","guid: "+Guid.NewGuid().ToString("N")));
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            // An autonomous loop uses one clip, no trigger parameters or Button.
            path=folder+"/Loop.aui";
            Write(@"<view name=""Loop"" id=""root""><image id=""icon"" src=""Category01_0.png"" frames=""Category01_0.png;Category01_1.png"" frame-rate=""5""/></view>");
            var loop=Find(AssetDatabase.LoadAssetAtPath<GameObject>(path),"icon");
            Assert.IsNull(loop.GetComponent<Button>());
            var loopController=(UnityEditor.Animations.AnimatorController)loop.GetComponent<Animator>().runtimeAnimatorController;
            Assert.AreEqual(0,loopController.parameters.Length);Assert.AreEqual(1,loopController.animationClips.Length);
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(loopController.animationClips[0]).loopTime);
            path=folder+"/Swap.aui";
            Write(@"<view name=""Swap"" id=""root""><style>.swap { background: sprite(Category01_0.png); height: 50; }.swap:hover { background: sprite(Category01_1.png); }</style><button id=""swap"" class=""swap"">Swap</button></view>");
            var swap=Find(AssetDatabase.LoadAssetAtPath<GameObject>(path),"swap").GetComponent<Button>();
            Assert.AreEqual(Selectable.Transition.SpriteSwap,swap.transition);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(folder+"/Category01_0.png"),swap.GetComponent<Image>().sprite);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(folder+"/Category01_1.png"),swap.spriteState.highlightedSprite);
        }
        [Test] public void NativeMotionSelectableTriggersEvaluateController()
        {
            Write(@"<view name=""Regen"" id=""root""><style>.b { transition: all 100ms linear; background: #123456; }
                .light { opacity: 0; background: #FFFFFF; }.light:hover { opacity: 1; }.light:pressed { opacity: .25; }</style>
                <button id=""b"" animate=""true"" class=""b"" style=""width: 100; height: 40""><panel id=""light"" class=""light"" state-owner=""button"" style=""anchor: fill""/></button></view>");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.IsNotNull(asset);instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var go=Find(instance,"b");var button=go.GetComponent<Button>();var animator=go.GetComponent<Animator>();var light=Find(instance,"light").GetComponent<CanvasGroup>();
            var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            var es=new GameObject("Motion test EventSystem",typeof(UnityEngine.EventSystems.EventSystem));
            try
            {
                animator.Rebind();animator.Update(0);
                var e=new UnityEngine.EventSystems.PointerEventData(es.GetComponent<UnityEngine.EventSystems.EventSystem>()){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
                void Advance(){for(int i=0;i<20;i++)animator.Update(.02f);}
                button.OnPointerEnter(e);Advance();Assert.AreEqual(1,light.alpha,.01f);
                button.OnPointerDown(e);Advance();Assert.AreEqual(.25f,light.alpha,.01f);
                button.OnPointerUp(e);button.OnPointerExit(e);Advance();Assert.AreEqual(0,light.alpha,.01f);
                // Rapid enter/leave interrupts the running transition and returns to Normal.
                button.OnPointerEnter(e);animator.Update(.02f);button.OnPointerExit(e);Advance();Assert.AreEqual(0,light.alpha,.01f);
            }
            finally{Object.DestroyImmediate(es);}
        }
        [Test] public void ArrivalGuideImportsWithOneLifecycleAnimatorAndNativeSkins()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides");
            File.Copy(Path.Combine(source,"ArrivalGuide.auis"),folder+"/ArrivalGuide.auis");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            path=folder+"/ArrivalGuide.aui";Write(File.ReadAllText(Path.Combine(source,"ArrivalGuide.aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.IsNotNull(asset);
            Assert.AreEqual(1,asset.GetComponentsInChildren<Animator>(true).Length);
            Assert.AreEqual(12,asset.GetComponentsInChildren<Button>(true).Count(b=>b.transition==Selectable.Transition.ColorTint));
            AssertProcedural(asset,"sheet","titleArt","controls","controls_index");
            Assert.AreEqual(12,asset.GetComponentsInChildren<Button>(true).Length);
        }
        static void AssertProcedural(GameObject root,params string[] ids)
        {
            foreach(var id in ids)
            {
                var image=Find(root,id).GetComponent<Image>();
                Assert.NotNull(image,id);Assert.IsNull(image.sprite,id);
                Assert.NotNull(image.material,id);
                Assert.AreEqual(SdfPanelMaterials.ShaderPath,AssetDatabase.GetAssetPath(image.material.shader),id);
            }
        }
        [Test] public void NestedNavigationImportsSeparateControllersAndRetainsChildState()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides/NestedNavigation.aui");
            path=folder+"/NestedNavigation.aui";Write(File.ReadAllText(source));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var outer=Find(instance,"outerHost").GetComponent<Animator>();var inner=Find(instance,"innerHost").GetComponent<Animator>();
            Assert.NotNull(outer);Assert.NotNull(inner);
            Assert.IsFalse(outer.keepAnimatorStateOnDisable);Assert.IsTrue(inner.keepAnimatorStateOnDisable);
            Assert.AreEqual(2,instance.GetComponentsInChildren<Animator>(true).Length);
            var innerClip=inner.runtimeAnimatorController.animationClips.Single(c=>c.name=="pages-innerPages-clip-audio~display");
            var leave=outer.runtimeAnimatorController.animationClips.Single(c=>c.name=="pages-outerPages-clip-settings~overview");
            var revisit=outer.runtimeAnimatorController.animationClips.Single(c=>c.name=="pages-outerPages-clip-overview~settings");
            Assert.IsFalse(AnimationUtility.GetCurveBindings(leave).Any(b=>b.path.Contains("DUI|innerPages|")));
            innerClip.SampleAnimation(inner.gameObject,innerClip.length);
            var display=Find(instance,"display");var contrast=Find(instance,"contrast").GetComponent<Toggle>();
            Assert.IsTrue(display.activeSelf);contrast.isOn=true;
            leave.SampleAnimation(outer.gameObject,leave.length);Assert.IsFalse(display.activeInHierarchy);
            revisit.SampleAnimation(outer.gameObject,revisit.length);
            Assert.IsTrue(display.activeInHierarchy);Assert.IsTrue(contrast.isOn);
            Assert.IsFalse(Find(instance,"audio").activeSelf);
        }

        [Test] public void MasterDetailImportsMenuAndPageLocalRequests()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            path=folder+"/MasterDetailGuide.aui";
            Write(File.ReadAllText(Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides/MasterDetailGuide.aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var host=Find(instance,"host");var animator=host.GetComponent<Animator>();Assert.NotNull(animator);
            var menu=Find(instance,"menu").GetComponent<CanvasGroup>();Assert.NotNull(menu);
            var output=Find(instance,"outputItem").GetComponent<Button>();var input=Find(instance,"inputItem").GetComponent<Button>();
            var next=Find(instance,"nextInput").GetComponent<Button>();
            Assert.IsFalse(output.interactable);Assert.IsTrue(input.interactable);
            Assert.AreEqual(output.colors.selectedColor,output.colors.disabledColor);
            Assert.AreSame(animator,next.onClick.GetPersistentTarget(0));Assert.AreEqual("SetTrigger",next.onClick.GetPersistentMethodName(0));
            var clip=animator.runtimeAnimatorController.animationClips.Single(c=>c.name=="pages-details-clip-output~input");
            clip.SampleAnimation(host,clip.length*.5f);Assert.IsFalse(menu.blocksRaycasts);Assert.IsFalse(output.interactable);Assert.IsFalse(input.interactable);
            clip.SampleAnimation(host,clip.length);Assert.IsTrue(menu.blocksRaycasts);Assert.IsTrue(output.interactable);Assert.IsFalse(input.interactable);
            Assert.IsTrue(Find(instance,"input").activeSelf);Assert.IsFalse(Find(instance,"output").activeSelf);
        }

        [Test] public void DisclosureUsesNativeTogglesAndRetainsInactiveContent()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            path=folder+"/DisclosureGuide.aui";
            Write(File.ReadAllText(Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides/DisclosureGuide.aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var library=Find(instance,"libraryHeader").GetComponent<Toggle>();
            var filters=Find(instance,"filtersHeader").GetComponent<Toggle>();
            var signal=Find(instance,"signalHeader").GetComponent<Toggle>();
            var display=Find(instance,"displayHeader").GetComponent<Toggle>();
            Assert.IsNull(library.group);Assert.IsNull(filters.group);
            Assert.AreSame(signal.group,display.group);Assert.IsTrue(signal.group.allowSwitchOff);
            Assert.IsTrue(Find(instance,"signalBody").activeSelf);Assert.IsFalse(Find(instance,"displayBody").activeSelf);
            Assert.AreSame(Find(instance,"libraryBody"),library.onValueChanged.GetPersistentTarget(0));
            Assert.AreEqual("SetActive",library.onValueChanged.GetPersistentMethodName(0));
            // Invoke the baked native events as a deterministic edit-mode fixture.
            filters.onValueChanged.Invoke(true);library.onValueChanged.Invoke(false);
            Assert.IsTrue(Find(instance,"filtersBody").activeSelf);Assert.IsFalse(Find(instance,"filtersBody").activeInHierarchy);
            library.onValueChanged.Invoke(true);Assert.IsTrue(Find(instance,"filtersBody").activeInHierarchy);
            var volume=Find(instance,"volume").GetComponent<Slider>();volume.value=79;
            signal.onValueChanged.Invoke(false);display.onValueChanged.Invoke(true);
            signal.onValueChanged.Invoke(true);Assert.AreEqual(79,volume.value);
            Assert.IsEmpty(instance.GetComponentsInChildren<Animator>(true));
        }

        [Test] public void NoticeGuideImportsNativeManualNoticesWithoutAnAnimator()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            path=folder+"/NoticeGuide.aui";
            Write(File.ReadAllText(Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides/NoticeGuide.aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var saved=Find(instance,"saved");var offline=Find(instance,"offline");
            Assert.IsFalse(saved.activeSelf);Assert.IsFalse(offline.activeSelf);
            var show=Find(instance,"save").GetComponent<Button>();
            var hide=Find(instance,"dismissSaved").GetComponent<Button>();
            Assert.AreSame(saved,show.onClick.GetPersistentTarget(0));Assert.AreEqual("SetActive",show.onClick.GetPersistentMethodName(0));
            show.onClick.Invoke();Find(instance,"connection").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(saved.activeSelf);Assert.IsTrue(offline.activeSelf);
            Assert.IsTrue(Find(instance,"volume").GetComponent<Slider>().IsInteractable());
            hide.onClick.Invoke();Assert.IsFalse(saved.activeSelf);Assert.IsTrue(offline.activeSelf);
            Assert.IsEmpty(instance.GetComponentsInChildren<Animator>(true));
        }

        [Test] public void PresentationShowcaseImportsWithDefaultBackend()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/00 Start Here");
            Directory.CreateDirectory(folder+"/00 Start Here");
            Directory.CreateDirectory(folder+"/03 Resources");
            // Reproduce a fresh sample copy: source and audio first appear together.
            File.Copy(Path.Combine(source,"../03 Resources/GuideClick.wav"),folder+"/03 Resources/GuideClick.wav");
            path=folder+"/00 Start Here/PresentationShowcase.aui";
            File.WriteAllText(path,File.ReadAllText(Path.Combine(source,"PresentationShowcase.aui")));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            Assert.AreEqual(PresentationBackend.Animator,((ViewImporter)AssetImporter.GetAtPath(path)).presentationBackend);
            AssertProcedural(asset,"mast","sections","details","deviceA","deviceB");
            Assert.NotNull(asset.GetComponentInChildren<Slider>(true));
            var dropdown=asset.GetComponentInChildren<TMP_Dropdown>(true);
            Assert.NotNull(dropdown);
            CollectionAssert.AreEqual(new[]{"Direct","Stereo","Wide"},dropdown.options.Select(o=>o.text).ToArray());
            Assert.AreEqual(1,dropdown.value);
            Assert.NotNull(asset.GetComponentInChildren<ScrollRect>(true));
            var sound=asset.GetComponentsInChildren<AudioSource>(true).Single();
            Assert.NotNull(sound.clip);Assert.AreEqual("GuideClick",sound.clip.name);
            var modal=asset.GetComponentsInChildren<Animator>(true).Select(a=>a.runtimeAnimatorController)
                .OfType<UnityEditor.Animations.AnimatorController>()
                .Single(c=>c.layers.Any(l=>l.name=="modal-details-visibility"));
            Assert.NotNull(modal.layers.First(l=>l.name=="modal-details-visibility").stateMachine.defaultState);
            Assert.IsEmpty(Directory.GetFiles(folder,"*.png"));
        }
        [Test] public void NativeDropdownOptionsDoNotRequireHierarchyIds()
        {
            Write(@"<view name=""Regen"" id=""root"" width=""300"" height=""180""><select id=""choice"" value=""1""><option>First</option><option id=""second"">Second</option><option>Third</option></select></view>");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            var dropdown=asset.GetComponentInChildren<TMP_Dropdown>(true);
            Assert.NotNull(dropdown);Assert.AreEqual(1,dropdown.value);
            CollectionAssert.AreEqual(new[]{"First","Second","Third"},dropdown.options.Select(o=>o.text).ToArray());
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            Assert.NotNull(PrefabAuthoring.Reimport(path));
        }

        [Test] public void EarlyDependencyDiscoveryResolvesOnlyReferencedPrefabAndAudio()
        {
            const string markup=@"<view name=""Regen"" id=""root"">
<component name=""Cue""><prop name=""sound""/><button id=""cue"" click-sound=""{sound}"">Click</button></component>
<prefab id=""chip"" src=""../StatusChip.prefab""/><Cue id=""one"" sound=""../GuideClick.wav""/><Cue id=""two"" sound=""../GuideClick.wav""/>
<prefab id=""nested"" src=""Nested.aui""/></view>";
            CollectionAssert.AreEquivalent(new[]{folder+"/StatusChip.prefab",folder+"/GuideClick.wav"},
                AuthoringCompiler.EarlyArtifactDependencies(folder+"/Views/Regen.aui",markup).ToArray());
        }

        [Test] public void DependencySnapshotDeduplicatesExpandedReferencesAndRetainsMissingSources()
        {
            const string markup=@"<view name=""Regen"" id=""root"">
<component name=""Cue""><prop name=""sound""/><button id=""cue"" click-sound=""{sound}"">Click</button></component>
<Cue id=""a"" sound=""GuideClick.wav""/><Cue id=""b"" sound=""GuideClick.wav""/>
<prefab id=""chip"" src=""Missing.prefab"" style=""width: 40; height: 20""/><text id=""label"">Label</text>
<panel id=""art"" style=""background: sprite(Missing.png) #FFFFFF""/></view>";
            var result=AuthoringCompiler.Compile(path,markup);
            Assert.IsFalse(result.HasErrors,string.Join("\n",result.Diagnostics.Items));
            var plan=AuthoringCompiler.CollectDependencies(path,result,TMP_Settings.defaultFontAsset);
            var explicitOnly=AuthoringCompiler.CollectDependencies(path,result,TMP_Settings.defaultFontAsset,false);
            CollectionAssert.AreEquivalent(new[]{folder+"/GuideClick.wav",folder+"/Missing.prefab"},plan.Early);
            foreach(var name in new[]{"GuideClick.wav","Missing.prefab","Missing.png","Regen.auis"})
            {
                Assert.That(plan.Sources,Does.Contain(folder+"/"+name));
                Assert.That(plan.Explicit,Does.Contain(folder+"/"+name));
            }
            Assert.That(plan.Sources,Does.Contain(AssetDatabase.GetAssetPath(TMP_Settings.defaultFontAsset)));
            Assert.IsFalse(plan.Explicit.Contains(AssetDatabase.GetAssetPath(TMP_Settings.defaultFontAsset)));
            CollectionAssert.AreEquivalent(explicitOnly.Sources,plan.Explicit);
            CollectionAssert.AreEquivalent(plan.Sources,AuthoringCompiler.Dependencies(path,result,TMP_Settings.defaultFontAsset));
        }

        [Test] public void AllPresentationSourcesCompileWithNativeAuthoring()
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation");
            var failures=new System.Collections.Generic.List<string>();
            Assert.IsTrue(File.Exists(Path.Combine(source,"00 Start Here/PresentationShowcase.aui")));
            foreach(var file in Directory.GetFiles(source,"*",SearchOption.AllDirectories).Where(f=>f.EndsWith(".aui",StringComparison.Ordinal)||f.EndsWith(".aui.txt",StringComparison.Ordinal)))
            {
                string compilePath=file.EndsWith(".txt",StringComparison.Ordinal)?file.Substring(0,file.Length-4):file;
                var result=AuiCompiler.Compile(File.ReadAllText(file),compilePath,new AuiCompileOptions{AuthoringOnly=true,ReadFile=f=>File.Exists(f)?File.ReadAllText(f):null});
                if(result.HasErrors)failures.Add(file+": "+string.Join("\n",result.Diagnostics.Items));
            }
            Assert.IsEmpty(failures,string.Join("\n\n",failures));
        }
        [TestCase("ContextGuide")]
        [TestCase("ModalGuide")]
        [TestCase("PopupGuide")]
        [TestCase("TooltipGuide")]
        [TestCase("PageGuide")]
        public void GuideImportsWithoutRasterChrome(string name)
        {
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            var source=Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides");
            Directory.CreateDirectory(folder+"/01 Feature Guides");
            Directory.CreateDirectory(folder+"/03 Resources");
            File.Copy(Path.Combine(source,"../03 Resources/Guide.auis"),folder+"/03 Resources/Guide.auis");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            path=folder+"/01 Feature Guides/"+name+".aui";
            Write(File.ReadAllText(Path.Combine(source,name+".aui")));
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(asset);
            Assert.IsFalse(AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single().hasErrors);
            AssertProcedural(asset,"sheet","titleArt");
            Assert.IsEmpty(Directory.GetFiles(folder,"*.png"));
        }
        [Test] public void LifecycleClipsStaggerAndGateInputWithoutSidecars()
        {
            Write(@"<view name=""Regen"" id=""root"" width=""400"" height=""160"" style=""stagger: .1""><panel id=""one"" style=""height: 40; enter: fade 200ms linear; exit: fade 100ms linear""/><panel id=""two"" style=""height: 40; enter: fade-scale 200ms out-quad; exit: fade 100ms linear""/><button id=""close"" motion-action=""exit"">Close</button></view>");
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.IsNotNull(asset);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var animator=instance.GetComponentInChildren<Animator>();Assert.IsNotNull(animator);
            var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            var enter=clips.Single(c=>c.name=="lifecycle-enter");var exit=clips.Single(c=>c.name=="lifecycle-exit");
            var one=Find(instance,"one").GetComponent<CanvasGroup>();var two=Find(instance,"two").GetComponent<CanvasGroup>();var gate=animator.GetComponent<CanvasGroup>();
            enter.SampleAnimation(animator.gameObject,.05f);Assert.AreEqual(.25f,one.alpha,.03f);Assert.AreEqual(0,two.alpha,.001f);Assert.IsFalse(gate.blocksRaycasts);
            enter.SampleAnimation(animator.gameObject,.2f);Assert.AreEqual(.75f,two.alpha,.03f);
            enter.SampleAnimation(animator.gameObject,.31f);Assert.AreEqual(1,two.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
            exit.SampleAnimation(animator.gameObject,.21f);Assert.AreEqual(0,gate.alpha,.001f);Assert.IsFalse(gate.blocksRaycasts);
            var close=Find(instance,"close").GetComponent<Button>();Assert.AreEqual(animator,close.onClick.GetPersistentTarget(0));
            long clipId=LocalId(enter);PrefabAuthoring.Reimport(path);
            Assert.AreEqual(clipId,LocalId(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c=>c.name=="lifecycle-enter")));
            Assert.IsEmpty(Directory.GetFiles(folder,"*.prefab"));Assert.IsEmpty(Directory.GetFiles(folder,"*.anim"));Assert.IsEmpty(Directory.GetFiles(folder,"*.controller"));
        }
        [Test] public void WorldResizeAndDependencyReimport()
        {
            var style=Path.ChangeExtension(path,"auis");File.WriteAllText(style,"text { font-size: 20; }");
            AssetDatabase.ImportAsset(style,ImportAssetOptions.ForceSynchronousImport);
            Write(Source(""));var asset=ImportAs(ViewOutput.WorldCanvas);
            instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            var canvas=(RectTransform)instance.GetComponentInChildren<Canvas>().transform;
            var panel=(RectTransform)canvas.GetChild(0);LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            float oldWidth=((RectTransform)Find(instance,"grow").transform).rect.width;
            canvas.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,600);PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Assert.AreEqual(600,panel.rect.width,.01f);Assert.Greater(((RectTransform)Find(instance,"grow").transform).rect.width,oldWidth);
            File.WriteAllText(style,"text { font-size: 32; }");AssetDatabase.ImportAsset(style,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.AreEqual(32,Find(asset,"grow").GetComponent<TextMeshProUGUI>().fontSize);
        }
    }
}
