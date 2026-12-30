// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DeclarativeUGUI.Editor;
using Armagan.AUI.Editor;

namespace Armagan.AUI.Tests
{
    public sealed class VrcPresentationTests
    {
        [Test] public void PreparedProgramImportsNativeTweenDriver()
        {
            string folder="Assets/DUI-VrcTest-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";
            try
            {
                File.WriteAllText(path,@"<view name=""Test"" id=""root"" style=""enter: fade 200ms linear; exit: fade 100ms linear""><button id=""close"" motion-action=""exit"">Close</button></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var program=AuiProgramAssets.Find("Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcPresentation.cs");
                Assert.IsTrue(AuiProgramAssets.HasProgram(program),"Compile the package's UdonSharp programs first, or use Prepare VRCTween runtime program on a view.");
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.IsNotNull(root);
                var driver=root.GetComponentInChildren<AuiVrcPresentation>(true);Assert.IsNotNull(driver);
                Assert.IsNotNull(root.GetComponentInChildren<Button>().onClick.GetPersistentTarget(0));
                Assert.AreEqual("SendCustomEvent",root.GetComponentInChildren<Button>().onClick.GetPersistentMethodName(0));
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>());Assert.IsEmpty(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }
        [Test] public void NestedNavigationSerializesAncestorGate()
        {
            string folder="Assets/DUI-Nested-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/NestedNavigation.aui";
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                File.Copy(Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides/NestedNavigation.aui"),path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var drivers=root.GetComponentsInChildren<AuiVrcPages>(true);
                Assert.AreEqual(2,drivers.Length);
                var inner=drivers.Single(d=>d.ancestorPages!=null&&d.ancestorPages.Length==1);
                var outer=drivers.Single(d=>d!=inner);
                Assert.AreSame(outer.pages[1],inner.ancestorPages[0]);
                Assert.AreEqual(1,outer.defaultIndex);Assert.AreEqual(0,inner.defaultIndex);
                Assert.IsTrue(inner.sequential);
                
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void MasterDetailUsesExistingPageDriverAndLocalLinks()
        {
            string folder="Assets/DUI-MasterDetail-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/MasterDetailGuide.aui";
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                File.Copy(Path.Combine(package.resolvedPath,"Samples~/Presentation/01 Feature Guides/MasterDetailGuide.aui"),path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentsInChildren<AuiVrcPages>(true).Single();
                Assert.AreEqual(3,driver.pages.Length);Assert.AreEqual(3,driver.tabs.Length);
                Assert.IsTrue(driver.strip.name.StartsWith("DUI|menu|"));
                Assert.IsTrue(driver.tabs[0].name.StartsWith("DUI|outputItem|"));
                Assert.IsFalse(driver.tabs[0].interactable);
                var next=root.GetComponentsInChildren<Button>(true).Single(b=>b.name.StartsWith("DUI|nextInput|"));
                Assert.AreEqual(UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver),next.onClick.GetPersistentTarget(0));
                Assert.AreEqual("SendCustomEvent",next.onClick.GetPersistentMethodName(0));
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void NavigationHistoryImportsIndependentNestedHistories()
        {
            string folder="Assets/DUI-History-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/History.aui";
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                File.WriteAllText(path,@"<view name=""Test"" id=""root""><text id=""placeholder"">Test</text></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                File.Copy(Path.Combine(package.resolvedPath,"Samples~/Presentation/02 Advanced Templates/NavigationHistory.aui.txt"),path,true);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var drivers=root.GetComponentsInChildren<AuiVrcPages>(true);
                Assert.AreEqual(2,drivers.Length);
                var outer=drivers.Single(d=>d.historyCapacity==16);var inner=drivers.Single(d=>d.historyCapacity==8);
                Assert.AreSame(outer.pages[1],inner.ancestorPages[0]);
                foreach(var driver in drivers)
                {
                    Assert.AreEqual(1,driver.backButtons.Length);Assert.AreEqual(1,driver.forwardButtons.Length);
                    Assert.IsFalse(driver.backButtons[0].interactable);Assert.IsFalse(driver.forwardButtons[0].interactable);
                    Assert.AreSame(UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver),driver.backButtons[0].onClick.GetPersistentTarget(0));
                    Assert.AreEqual("SendCustomEvent",driver.backButtons[0].onClick.GetPersistentMethodName(0));
                    Assert.AreEqual("SendCustomEvent",driver.forwardButtons[0].onClick.GetPersistentMethodName(0));
                }
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void AnimatedDisclosureImportsClippedNativeFlowBodies()
        {
            string folder="Assets/DUI-Disclosure-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Disclosure.aui";
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                File.WriteAllText(path,@"<view name=""Test"" id=""root""><text id=""placeholder"">Test</text></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                File.Copy(Path.Combine(package.resolvedPath,"Samples~/Presentation/02 Advanced Templates/DisclosureGuide.aui.txt"),path,true);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var drivers=root.GetComponentsInChildren<AuiVrcDisclosure>(true);Assert.AreEqual(4,drivers.Length);
                foreach(var driver in drivers)
                {
                    Assert.AreSame(driver.header.gameObject,driver.gameObject);
                    Assert.AreSame(driver.body.GetComponent<LayoutElement>(),driver.item);
                    Assert.AreSame(driver.body.GetComponent<CanvasGroup>(),driver.gate);
                    Assert.NotNull(driver.body.GetComponent<RectMask2D>());
                    Assert.AreEqual(driver.header.isOn,driver.body.gameObject.activeSelf);
                    Assert.AreEqual(.18f,driver.duration,.0001f);
                    Assert.AreSame(UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver),driver.header.onValueChanged.GetPersistentTarget(0));
                    Assert.AreEqual("SendCustomEvent",driver.header.onValueChanged.GetPersistentMethodName(0));
                }
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void NoticeGuideImportsIndependentTimedSurfaces()
        {
            string folder="Assets/DUI-Notice-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Notice.aui";
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                File.WriteAllText(path,@"<view name=""Test"" id=""root""><text id=""placeholder"">Test</text></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                File.Copy(Path.Combine(package.resolvedPath,"Samples~/Presentation/02 Advanced Templates/NoticeGuide.aui.txt"),path,true);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var drivers=root.GetComponentsInChildren<AuiVrcNotice>(true);Assert.AreEqual(3,drivers.Length);
                var saved=drivers.Single(d=>d.surface.name.StartsWith("DUI|saved|"));
                Assert.AreEqual(3f,saved.timeout);Assert.AreEqual(.18f,saved.duration,.0001f);
                foreach(var driver in drivers)
                {
                    Assert.IsFalse(driver.surface.gameObject.activeSelf);
                    Assert.AreNotSame(driver.surface.gameObject,driver.gameObject);
                    Assert.AreSame(driver.surface.transform.parent,driver.transform.parent);
                }
                var show=root.GetComponentsInChildren<Button>(true).Single(b=>b.name.StartsWith("DUI|save|"));
                Assert.AreSame(UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(saved),show.onClick.GetPersistentTarget(0));
                Assert.AreEqual("SendCustomEvent",show.onClick.GetPersistentMethodName(0));
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void SharedDetailsImportsOneContextSurface()
        {
            string folder="Assets/DUI-SharedDetails-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                File.WriteAllText(path,@"<view name=""Test"" id=""root""><text id=""placeholder"">Test</text></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                File.Copy(Path.Combine(package.resolvedPath,"Samples~/Presentation/02 Advanced Templates/SharedDetails.aui.txt"),path,true);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentsInChildren<AuiVrcModal>(true).Single();
                Assert.AreEqual(.22f,driver.enterDuration,.001f);Assert.AreEqual(.14f,driver.exitDuration,.001f);
                Assert.AreEqual(3,driver.enterEffect);Assert.AreEqual(2,driver.exitEffect);
                Assert.NotNull(driver.contents);Assert.IsTrue(driver.contents.scoped);
                Assert.AreEqual(3,driver.contents.targets.Length);
                Assert.AreEqual(.27f,driver.contentEnterTime,.001f);Assert.AreEqual(.18f,driver.contentExitTime,.001f);
                Assert.AreEqual(.09f,driver.contents.enterDelay[2],.001f);
                Assert.AreEqual(.09f,driver.contents.exitDelay[2],.001f);
                Assert.IsTrue(driver.fitViewport);Assert.AreEqual(16,driver.margin,.001f);
                Assert.AreEqual(new Vector2(380,200),driver.preferredSize);
                Assert.AreEqual(2,driver.enterEase);Assert.AreEqual(1,driver.exitEase);
                Assert.AreEqual(2,driver.contextOpeners.Length);Assert.AreEqual(2,driver.textTargets.Length);
                Assert.AreEqual(4,driver.textSources.Length);Assert.IsFalse(driver.dialog.gameObject.activeSelf);
                Assert.IsTrue(driver.textSources[0].text.StartsWith("Near-field"));
                Assert.IsTrue(driver.textSources[2].text.StartsWith("Headphone"));
                Assert.IsTrue(driver.textTargets[0].name.StartsWith("DUI|detailName|"));
                Assert.IsTrue(driver.contextOpeners[1].name.StartsWith("DUI|amplifierDetails|"));
                var ub=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
                Assert.NotNull(ub);Assert.IsTrue(ub.publicVariables.TryGetVariableValue("textSources",out object values));
                CollectionAssert.AreEqual(driver.textSources,(TMPro.TMP_Text[])values);
                Assert.AreEqual("SendCustomEvent",driver.contextOpeners[1].onClick.GetPersistentMethodName(0));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void SharedAnchoredPopupImportsOneSurfaceWithDistinctTriggerEvents()
        {
            string folder="Assets/DUI-SharedPopup-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";
            try
            {
                File.WriteAllText(path,@"<view name=""Test"" id=""root"" width=""400"" height=""300""><button id=""first"" open-modal=""menu"">First</button><button id=""second"" open-modal=""menu"">Second</button><modal id=""menu"" enabled=""false"" modal-presentation=""popup"" style=""position: absolute; left: 80; top: 80; width: 120; height: 100; background: #334F70""><button id=""done"" close-modal=""menu"">Done</button></modal></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                File.WriteAllText(path,File.ReadAllText(path).Replace("modal-presentation=\"popup\"","modal-presentation=\"popup\" popup-side=\"right\"").Replace("position: absolute; left: 80; top: 80; ",""));
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentsInChildren<AuiVrcModal>(true).Single();
                Assert.IsNull(driver.popupAnchor);Assert.AreEqual(2,driver.popupAnchors.Length);
                Assert.IsFalse(driver.dialog.gameObject.activeSelf);
                var first=root.GetComponentsInChildren<Button>(true).Single(b=>b.name.StartsWith("DUI|first|"));
                var second=root.GetComponentsInChildren<Button>(true).Single(b=>b.name.StartsWith("DUI|second|"));
                Assert.AreEqual(first.transform,driver.popupAnchors[0]);Assert.AreEqual(second.transform,driver.popupAnchors[1]);
                var ub=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
                Assert.NotNull(ub);Assert.AreEqual(ub,first.onClick.GetPersistentTarget(0));Assert.AreEqual(ub,second.onClick.GetPersistentTarget(0));
                Assert.AreEqual("SendCustomEvent",first.onClick.GetPersistentMethodName(0));Assert.AreEqual("SendCustomEvent",second.onClick.GetPersistentMethodName(0));
                Assert.IsTrue(ub.publicVariables.TryGetVariableValue("popupAnchors",out object anchors));
                CollectionAssert.AreEqual(driver.popupAnchors,(RectTransform[])anchors);
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [TestCase(false)]
        [TestCase(true)] public void ImportsPopupWithNativeRaycastShieldAndNoAnimator(bool anchored)
        {
            string folder="Assets/DUI-OverlayTest-"+Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";
            try
            {
                File.WriteAllText(path,@"<view name=""Test"" id=""root"" width=""400"" height=""300""><panel id=""body"" style=""height: 80""><button id=""open"" open-modal=""help"">Open</button></panel><modal id=""help"" modal-presentation=""popup"" enabled=""false"" dismissable=""true"" modal-duration=""0.2"" style=""position: absolute; right: 12; top: 64; width: 240; height: 160; padding: 8; background: #334F70""><text id=""message"">Help</text><button id=""close"" close-modal=""help"">Close</button></modal></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var program=AuiProgramAssets.Find("Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcModal.cs");
                Assert.IsTrue(AuiProgramAssets.HasProgram(program),"Prepare VRCTween runtime programs first.");
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);
                settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                if(anchored)
                {
                    File.WriteAllText(path,File.ReadAllText(path).Replace("modal-presentation=\"popup\"","modal-presentation=\"popup\" popup-side=\"below\" popup-gap=\"8\"").Replace("position: absolute; right: 12; top: 64; ",""));
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                }
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentInChildren<AuiVrcModal>(true);Assert.NotNull(driver);
                Assert.NotNull(driver.dialog);Assert.NotNull(driver.backdrop);
                Assert.AreEqual(1,driver.underlying.Length);Assert.AreEqual(.2f,driver.duration,.001f);
                Assert.IsFalse(driver.dialog.gameObject.activeSelf);Assert.IsFalse(driver.backdrop.gameObject.activeSelf);
                Assert.AreEqual(0,driver.backdrop.GetComponent<Image>().color.a);
                Assert.IsTrue(driver.backdrop.GetComponent<Image>().raycastTarget);
                var open=root.GetComponentsInChildren<Button>(true).Single(b=>b.name.StartsWith("DUI|open|"));
                if(anchored)
                {
                    Assert.AreEqual(open.transform,driver.popupAnchor);
                    Assert.AreEqual(0,driver.popupSide);Assert.AreEqual(8,driver.popupGap);
                }
                else Assert.IsNull(driver.popupAnchor);
                var ub=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
                Assert.NotNull(ub);Assert.AreEqual(ub,open.onClick.GetPersistentTarget(0));
                Assert.AreEqual("SendCustomEvent",open.onClick.GetPersistentMethodName(0));
                Assert.IsTrue(ub.publicVariables.TryGetVariableValue("dialog",out object target));
                Assert.AreEqual(driver.dialog,target);
                if(anchored)
                {
                    Assert.IsTrue(ub.publicVariables.TryGetVariableValue("popupAnchor",out object anchor));
                    Assert.AreEqual(driver.popupAnchor,anchor);
                }
                Assert.IsTrue(ub.publicVariables.TryGetVariableValue("underlying",out object groups));
                Assert.AreEqual(1,((CanvasGroup[])groups).Length);
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
                Assert.IsEmpty(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
                Assert.IsEmpty(Directory.GetFiles(folder,"*.prefab"));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void ImportsPageNavigationWithoutAnimatorOrAnimationClips()
        {
            string folder="Assets/DUI-PagesTest-"+Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";
            try
            {
                File.WriteAllText(path,@"<view name=""Test"" id=""root"" width=""400"" height=""300""><panel id=""host"" style=""width: 360; height: 260; gap: 8; align: stretch""><tabs id=""nav"" for=""guide"" style=""flex-direction: row; height: 40""><tab id=""tab_b"" page=""b"">B</tab><tab id=""tab_a"" page=""a"">A</tab></tabs><pages id=""guide"" mode=""sequential"" default=""b"" page-duration=""0.2"" clip=""true"" style=""height: 200""><page id=""a"" style=""enter: fade-scale-slide 220ms out-quad""><text id=""alpha"">Alpha</text></page><page id=""b"" style=""exit: fade 140ms in-quad""><text id=""beta"">Beta</text></page></pages></panel></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var program=AuiProgramAssets.Find("Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcPages.cs");
                Assert.IsTrue(AuiProgramAssets.HasProgram(program),"Prepare VRCTween runtime programs first.");
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);
                settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentInChildren<AuiVrcPages>(true);Assert.NotNull(driver);
                Assert.AreEqual(2,driver.pages.Length);Assert.AreEqual(2,driver.tabs.Length);
                Assert.AreEqual(1,driver.defaultIndex);Assert.AreEqual(.2f,driver.duration,.001f);
                Assert.IsTrue(driver.sequential);
                CollectionAssert.AreEqual(new[]{3,0},driver.enterEffect);CollectionAssert.AreEqual(new[]{0,0},driver.exitEffect);
                CollectionAssert.AreEqual(new[]{2,0},driver.enterEase);CollectionAssert.AreEqual(new[]{0,1},driver.exitEase);
                Assert.AreEqual(.22f,driver.enterDuration[0],.001f);Assert.AreEqual(.1f,driver.enterDuration[1],.001f);
                Assert.AreEqual(.1f,driver.exitDuration[0],.001f);Assert.AreEqual(.14f,driver.exitDuration[1],.001f);
                Assert.IsTrue(driver.tabs[0].name.StartsWith("DUI|tab_a|"));
                Assert.IsFalse(driver.pages[0].gameObject.activeSelf);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);
                Assert.IsTrue(driver.tabs[0].interactable);Assert.IsFalse(driver.tabs[1].interactable);
                var ub=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
                Assert.NotNull(ub);
                Assert.IsTrue(ub.publicVariables.TryGetVariableValue("pages",out object groups));
                Assert.AreEqual(2,((CanvasGroup[])groups).Length);
                Assert.AreEqual(ub,driver.tabs[0].onClick.GetPersistentTarget(0));
                Assert.AreEqual("SendCustomEvent",driver.tabs[0].onClick.GetPersistentMethodName(0));
                Assert.IsTrue(ub.publicVariables.TryGetVariableValue("tabs",out object buttons));
                Assert.AreEqual(2,((Button[])buttons).Length);
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
                Assert.IsEmpty(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
                Assert.IsEmpty(Directory.GetFiles(folder,"*.prefab"));
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void TooltipReusesExistingTweenStateDriver()
        {
            string folder="Assets/DUI-TipTest-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";
            try
            {
                File.WriteAllText(path,@"<view name=""Test"" id=""root"" width=""400"" height=""300""><button id=""owner"" animate=""true"" style=""width: 100; height: 40; transition: all 120ms linear; background: #334F70""><text id=""caption"">Info</text><panel id=""tip"" tooltip-side=""SIDE"" tooltip-gap=""8"" style=""width: 180; height: 60; padding: 8; background: #E6EEF6""><text id=""message"" wrap=""true"">Context</text></panel></button></view>".Replace("SIDE","above"));
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var program=AuiProgramAssets.Find("Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcStateMotion.cs");
                Assert.IsTrue(AuiProgramAssets.HasProgram(program),"Prepare VRCTween runtime programs first.");
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);
                settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentInChildren<AuiVrcStateMotion>(true);Assert.NotNull(driver);
                Assert.AreEqual(1,driver.alphaTargets.Length);
                var tip=driver.alphaTargets[0];Assert.IsTrue(tip.name.StartsWith("DUI|tip|"));
                CollectionAssert.AreEqual(new float[]{0,1,0,1,0},driver.alpha);
                Assert.AreEqual(0,tip.alpha);Assert.IsFalse(tip.blocksRaycasts);Assert.IsFalse(tip.interactable);
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
                Assert.IsEmpty(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
            }
            finally{AssetDatabase.DeleteAsset(folder);}
        }

        [Test] public void ImportsStateMotionAndSequencesWithoutAnimator()
        {
            string folder="Assets/DUI-StateTest-"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string path=folder+"/Test.aui";GameObject instance=null,es=null;
            try
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
                var sample=Path.Combine(package.resolvedPath,"Samples~/Presentation/03 Resources/Sprite Fixtures");
                foreach(var name in new[]{"Category01_0.png","Category01_1.png"})
                {
                    var dst=folder+"/"+name;File.Copy(Path.Combine(sample,name),dst);
                    File.WriteAllText(dst+".meta",System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(sample,name)+".meta"),"(?m)^guid: [0-9a-f]+$","guid: "+Guid.NewGuid().ToString("N")));
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                File.WriteAllText(path,@"<view name=""Test"" id=""root"" width=""320"" height=""180""><style>
                    view { enter: fade 200ms linear; exit: fade 100ms linear; }
                    .tile { height: 40; transition: all 120ms linear; background: none; }
                    .art { anchor: fill; } .art:hover { scale: 1.1; } .art:pressed { scale: .9; }
                    .shine { anchor: fill; opacity: 0; background: #FFFFFF; } .shine:hover { opacity: .5; } .shine:disabled { opacity: .2; }
                    </style><button id=""tile"" class=""tile"" animate=""true""><image id=""art"" class=""art"" src=""Category01_0.png"" frames=""Category01_0.png;Category01_1.png"" frame-rate=""5"" frame-state=""hover"" state-owner=""button""/><panel id=""shine"" class=""shine"" state-owner=""button""/></button>
                    <image id=""loop"" src=""Category01_0.png"" frames=""Category01_0.png;Category01_1.png"" frame-rate=""10"" style=""height: 40""/><button id=""close"" motion-action=""exit"">Close</button></view>");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var program=AuiProgramAssets.Find("Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcStateMotion.cs");
                Assert.IsTrue(AuiProgramAssets.HasProgram(program),"Prepare VRCTween runtime programs first.");
                var settings=(ViewImporter)AssetImporter.GetAtPath(path);settings.presentationBackend=PresentationBackend.VRCTween;settings.SaveAndReimport();
                var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(root);
                var driver=root.GetComponentInChildren<AuiVrcStateMotion>(true);Assert.NotNull(driver);
                Assert.NotNull(root.GetComponentInChildren<AuiVrcPresentation>(true));
                Assert.AreEqual(2,driver.buttons.Length);Assert.AreEqual(2,driver.frameImages.Length);Assert.AreEqual(4,driver.frames.Length);
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));Assert.IsEmpty(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>());
                Assert.IsEmpty(root.GetComponentsInChildren<EventTrigger>(true));Assert.IsEmpty(Directory.GetFiles(folder,"*.prefab"));
                var ub=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
                Assert.IsNotNull(ub);Assert.IsTrue(ub.publicVariables.TryGetVariableValue("frames",out object heapFrames));Assert.AreEqual(4,((Sprite[])heapFrames).Length);
                var signal=driver.signals[0];Assert.IsFalse(signal.raycastTarget);Assert.IsTrue(signal.GetComponent<LayoutElement>().ignoreLayout);
                Assert.AreEqual(Vector2.zero,signal.rectTransform.sizeDelta);Assert.AreEqual(driver.buttons[0],signal.GetComponentInParent<Button>());
                long LocalId(UnityEngine.Object o){Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string _,out long id));return id;}
                var signalId=LocalId(driver.stateSprites[1]);
                instance=(GameObject)PrefabUtility.InstantiatePrefab(root);
                var d=instance.GetComponentInChildren<AuiVrcStateMotion>();var b=d.buttons[0];var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
                es=new GameObject("EventSystem",typeof(EventSystem));var e=new PointerEventData(es.GetComponent<EventSystem>()){button=PointerEventData.InputButton.Left};
                b.OnPointerEnter(e);Assert.AreEqual(d.stateSprites[1],d.signals[0].overrideSprite);
                b.OnPointerDown(e);Assert.AreEqual(d.stateSprites[2],d.signals[0].overrideSprite);
                b.OnPointerUp(e);b.OnPointerExit(e);Assert.IsNull(d.signals[0].overrideSprite);
                b.interactable=false;Assert.AreEqual(d.stateSprites[4],d.signals[0].overrideSprite);
                File.AppendAllText(path,"\n<!-- stable reimport -->");AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                Assert.AreEqual(signalId,LocalId(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<AuiVrcStateMotion>().stateSprites[1]));
            }
            finally{if(instance!=null)UnityEngine.Object.DestroyImmediate(instance);if(es!=null)UnityEngine.Object.DestroyImmediate(es);AssetDatabase.DeleteAsset(folder);}
        }
    }
}
