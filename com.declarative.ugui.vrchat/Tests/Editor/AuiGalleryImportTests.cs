// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.IO;
using Armagan.AUI.Core;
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
        [Test]
        public void RecycledInputRangeRejectsLateKeyboardSubmitEvenAfterArmTimeout()
        {
            // C# proxy test, not a real Udon keyboard session.
            var owner=new GameObject("input owner");
            var other=new GameObject("other view");
            var panelObject=new GameObject("input panel");
            try
            {
                var view=owner.AddComponent<AuiView>();
                var different=other.AddComponent<AuiView>();
                var panel=panelObject.AddComponent<AuiInputPanel>();
                const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                var target=typeof(AuiInputPanel).GetField("_target",flags);
                var id=typeof(AuiInputPanel).GetField("_targetId",flags);
                Assert.IsNotNull(target);Assert.IsNotNull(id);
                target.SetValue(panel,view);id.SetValue(panel,7);
                view.inputResult="original";view.inputResultId=99;
                Assert.IsFalse(panel.IsOpen());
                panel.InvalidateRange(different,6,3);
                panel.InvalidateRange(view,0,7);
                panel.InvalidateRange(view,7,0);
                Assert.AreSame(view,target.GetValue(panel));
                panel.InvalidateRange(view,7,1);
                Assert.IsNull(target.GetValue(panel));Assert.AreEqual(-1,id.GetValue(panel));
                panel.OnEndEdit();panel.OnUrlEndEdit();
                Assert.AreEqual("original",view.inputResult);
                Assert.AreEqual(99,view.inputResultId);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(panelObject);
                UnityEngine.Object.DestroyImmediate(other);
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void CachedCompileObservesChangedImportedSpriteDimensions()
        {
            // Compile a temporary source directly, without generating controllers
            // or depending on a particular prepared sample installation.
            string leaf="DUI-ImageMetrics-"+Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets",leaf);
            string folder="Assets/"+leaf, spritePath=folder+"/probe.png";
            string source=Path.GetFullPath(folder+"/MetricsProbe.txt");
            try
            {
                File.WriteAllText(source,"<view name=\"MetricsProbe\" width=\"200\" height=\"120\"><image id=\"first\" src=\"probe.png\"/><image id=\"second\" src=\"probe.png\"/></view>");
                void Sprite(int width,int height)
                {
                    var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
                    try{File.WriteAllBytes(spritePath,texture.EncodeToPNG());}
                    finally{UnityEngine.Object.DestroyImmediate(texture);}
                    AssetDatabase.ImportAsset(spritePath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    var importer=(TextureImporter)AssetImporter.GetAtPath(spritePath);
                    if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single)
                    {
                        importer.textureType=TextureImporterType.Sprite;
                        importer.spriteImportMode=SpriteImportMode.Single;
                        importer.SaveAndReimport();
                    }
                }
                Sprite(16,8);
                AuiEditorEnv.InvalidateWorkspace("image metrics test");
                var settings=AuiEditorEnv.FindSettings();
                var ws=AuiEditorEnv.Scan(settings);
                var dependencies=new System.Collections.Generic.List<string>();
                var first=AuiEditorEnv.Compile(source,settings,ws,dependencies.Add);
                Assert.IsFalse(first.HasErrors,string.Join("\n",first.Diagnostics.Items));
                int a=first.Doc.FindById("first").Index,b=first.Doc.FindById("second").Index;
                Assert.AreEqual(16f,first.Layout[a].IntrinsicW,.01f);
                Assert.AreEqual(16f,first.Layout[b].IntrinsicW,.01f);
                var image=Path.GetFullPath(spritePath);
                Assert.IsTrue(dependencies.Any(d=>Path.GetFullPath(d)==image));
                dependencies.Clear();
                var same=AuiEditorEnv.Compile(source,settings,ws,dependencies.Add);
                Assert.AreSame(first,same);
                Assert.IsTrue(dependencies.Any(d=>Path.GetFullPath(d)==image),"Cache hits must retain asset invalidation.");
                Sprite(32,16);
                var resized=AuiEditorEnv.Compile(source,settings,ws,null);
                Assert.AreEqual(32f,resized.Layout[resized.Doc.FindById("first").Index].IntrinsicW,.01f);
                Assert.AreNotEqual(first.Hash,resized.Hash);
            }
            finally
            {
                AuiEditorEnv.ForgetCompile(source);
                AssetDatabase.DeleteAsset(folder);
                AuiEditorEnv.InvalidateWorkspace("image metrics test cleanup");
            }
        }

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
        [TestCase("NativeNavigationDemo")]
        [TestCase("NativePoolDemo")]
        [TestCase("NativeLibraryDemo")]
        [TestCase("SignalDeskDemo")]
        [TestCase("NativeVirtualListDemo")]
        [TestCase("AtmosphereControlsDemo")]
        [TestCase("ProceduralRuntimeDemo")]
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
        public void NativeSelectTooltipSortingSurvivesImportAndAuditDetectsRegression()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("ProceduralRuntimeDemo")),scene);
                var view=instance.GetComponentInChildren<AuiView>(true);
                int header=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="select#mode");
                Assert.GreaterOrEqual(header,0);
                int select=Array.IndexOf(view.selectElem,header);
                Assert.GreaterOrEqual(select,0);
                int tipIndex=view.tooltipElem[view.elemSignal[header]];
                var tip=view.elemObjects[tipIndex];
                var popup=view.elemObjects[view.selectPopupElem[select]];
                var tc=tip.GetComponent<Canvas>();
                var pc=popup.GetComponent<Canvas>();
                Assert.IsFalse(tip.activeSelf);Assert.IsFalse(popup.activeSelf);
                Assert.AreSame(view.elemObjects[header].transform,tip.transform.parent);
                Assert.AreSame(view.contentRect,popup.transform.parent);
                Assert.IsTrue(tc.overrideSorting);Assert.IsTrue(pc.overrideSorting);
                Assert.AreEqual(90,tc.sortingOrder);Assert.AreEqual(100,pc.sortingOrder);
                Assert.IsNull(tip.GetComponent<GraphicRaycaster>());
                Assert.IsNotNull(popup.GetComponent<GraphicRaycaster>());
                Assert.IsFalse(tip.GetComponent<CanvasGroup>().blocksRaycasts);
                Assert.IsTrue(tip.GetComponent<LayoutElement>().ignoreLayout);
                Assert.AreEqual(4,view.selectOptionCount[select]);
                for(int i=0;i<4;i++)
                {
                    var option=view.elemObjects[view.selectOptionFirst[select]+i];
                    Assert.AreSame(popup.transform,option.transform.parent);
                    Assert.AreEqual(i<3,option.activeSelf);
                }
                Assert.That(RuntimePrefabAudit.Inspect(instance),Is.Empty);

                // Recreate the malformed serialized state from the original report,
                // without modifying the imported asset or weakening the audit.
                var serialized=new SerializedObject(tc);
                serialized.FindProperty("m_OverrideSorting").boolValue=false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsFalse(tc.overrideSorting);
                Assert.IsTrue(RuntimePrefabAudit.Inspect(instance).Any(error=>error.Contains("Tooltip "+tipIndex+" must override Canvas sorting")));
                HorizonLayout.ConfigureOverlayCanvas(tip,false);
                Assert.That(RuntimePrefabAudit.Inspect(instance),Is.Empty);

                // Opening either Canvas must not reset the stored sorting layer.
                tip.SetActive(true);popup.SetActive(true);
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(tc.overrideSorting);Assert.IsTrue(pc.overrideSorting);
                Assert.Less(tc.sortingOrder,pc.sortingOrder);
                Assert.IsTrue(view._AuiPlaceNativeSelect(select));
                var bounds=view.contentRect.rect;
                var corners=new Vector3[4];
                ((RectTransform)popup.transform).GetWorldCorners(corners);
                foreach(var corner in corners)
                {
                    var p=view.contentRect.InverseTransformPoint(corner);
                    Assert.That(p.x,Is.InRange(bounds.xMin-.1f,bounds.xMax+.1f));
                    Assert.That(p.y,Is.InRange(bounds.yMin-.1f,bounds.yMax+.1f));
                }
                tip.SetActive(false);popup.SetActive(false);
                Assert.That(RuntimePrefabAudit.Inspect(instance),Is.Empty);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void AudioRackNestedNativeComponentMeasuresLiveCaption()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeAudioRack")),scene);
                var view=instance.GetComponentInChildren<AuiView>(true);
                var music=view.elemChildView.First(x=>x!=null);
                var wrapper=(RectTransform)music.transform;
                var caption=music.contentRect.GetComponentsInChildren<TextMeshProUGUI>(true)
                    .Single(t=>t.name=="text#channelCaption");
                Assert.IsNotNull(wrapper.GetComponent<VerticalLayoutGroup>());
                Assert.AreEqual(-1,wrapper.GetComponent<LayoutElement>().preferredHeight);
                void Rebuild()
                {
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                    Canvas.ForceUpdateCanvases();
                }
                caption.text="Music";Rebuild();
                float shortHeight=wrapper.rect.height;
                Assert.Greater(shortHeight,0);
                caption.text=string.Join(" ",Enumerable.Repeat("Long channel caption",8));
                Rebuild();
                Assert.Greater(wrapper.rect.height,shortHeight+10);
                Assert.AreEqual(wrapper.rect.width,music.contentRect.rect.width,.1f);
                Assert.AreEqual(wrapper.rect.height,music.contentRect.rect.height,.1f);
                Assert.AreEqual(Vector2.zero,music.contentRect.anchoredPosition);
                caption.text="Music";Rebuild();
                Assert.AreEqual(shortHeight,wrapper.rect.height,.1f);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void NativeNavigationSharesOriginalRuntimeTablesAndOverlayGeometry()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeNavigationDemo")),scene);
                var view=instance.GetComponentInChildren<AuiView>(true);
                Assert.IsFalse(view.layoutEnabled,"The original layout solver must not drive native flow.");
                Assert.AreEqual(1,view.pageGroupCount.Length);Assert.AreEqual(2,view.pageElem.Length);
                Assert.AreEqual(0,view.pageGroupDefault[0]);Assert.AreEqual(1,view.modalElem.Length);
                Assert.IsTrue(view.modalDismissable[0]);Assert.IsFalse(view.modalStartOpen[0]);
                Assert.That(view.pageTabSig,Has.All.GreaterThanOrEqualTo(0));
                var first=view.elemRects[view.pageElem[0]];var second=view.elemRects[view.pageElem[1]];
                Assert.AreSame(first.parent,second.parent);
                Assert.IsNull(first.parent.GetComponent<LayoutGroup>());
                foreach(var page in new[]{first,second})
                {
                    Assert.AreEqual(Vector2.zero,page.anchorMin);Assert.AreEqual(Vector2.one,page.anchorMax);
                    Assert.AreEqual(new Vector2(8,8),page.offsetMin);Assert.AreEqual(new Vector2(-8,-8),page.offsetMax);
                    Assert.IsTrue(page.GetComponent<LayoutElement>().ignoreLayout);
                    Assert.IsNotNull(page.GetComponent<VerticalLayoutGroup>());
                }
                Assert.IsTrue(first.gameObject.activeSelf);Assert.IsFalse(second.gameObject.activeSelf);
                var modal=view.elemRects[view.modalElem[0]];var scrim=view.elemRects[view.modalScrimElem[0]];
                Assert.IsFalse(modal.gameObject.activeSelf);Assert.IsFalse(scrim.gameObject.activeSelf);
                Assert.IsTrue(modal.GetComponent<LayoutElement>().ignoreLayout);Assert.IsTrue(scrim.GetComponent<LayoutElement>().ignoreLayout);
                Assert.AreEqual(new Vector2(.5f,.5f),modal.anchorMin);Assert.AreEqual(modal.anchorMin,modal.anchorMax);
                Assert.AreEqual(new Vector2(300,160),modal.sizeDelta);
                Assert.AreEqual(Vector2.zero,scrim.anchorMin);Assert.AreEqual(Vector2.one,scrim.anchorMax);
                Assert.AreEqual(scrim.GetSiblingIndex()+1,modal.GetSiblingIndex());
                var child=view.elemChildView.Single(v=>v!=null);Assert.AreSame(view,child.parentView);
                Assert.IsNull(child.GetComponent<Canvas>());
                var childRect=(RectTransform)child.transform;
                Assert.AreEqual(210,childRect.GetComponent<LayoutElement>().preferredWidth);
                Assert.AreEqual(40,childRect.GetComponent<LayoutElement>().preferredHeight);
                // Activate both pages and modal as the original runtime does while crossfading.
                // This is an editor geometry check, not execution of Udon's page/modal state machine.
                second.gameObject.SetActive(true);modal.gameObject.SetActive(true);scrim.gameObject.SetActive(true);
                var content=(RectTransform)modal.parent;var canvas=(RectTransform)view.GetComponent<Canvas>().transform;
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(content);Canvas.ForceUpdateCanvases();
                var oldSize=first.rect.size;var oldPosition=modal.anchoredPosition;
                canvas.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,canvas.rect.width+120);
                canvas.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,canvas.rect.height+80);
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(content);Canvas.ForceUpdateCanvases();
                Assert.Greater(first.rect.width,oldSize.x+100);Assert.Greater(first.rect.height,oldSize.y+60);
                Assert.AreEqual(first.rect.size,second.rect.size);
                Assert.AreEqual(new Vector2(300,160),modal.rect.size);
                Assert.AreEqual(oldPosition,modal.anchoredPosition);
                Assert.AreEqual(content.rect.size,scrim.rect.size);
                Assert.AreEqual(new Vector2(210,40),childRect.rect.size);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void NativeVirtualRepeatPreservesExtentAndRecyclesActualRows()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeVirtualListDemo")),scene);
                var v=instance.GetComponentInChildren<AuiView>(true);
                int e=Array.FindIndex(v.elemObjects,o=>o!=null&&o.name=="repeat#tracks"),r=v.RepeatIndexForElement(e);
                Assert.GreaterOrEqual(r,0);Assert.AreEqual(10,v.repeatMax[r]);
                var scroll=v.repeatVirtualScroll[r];var before=v.repeatVirtualBefore[r];var after=v.repeatVirtualAfter[r];
                Assert.AreSame(scroll.content,v.elemObjects[e].transform.parent);
                Assert.AreEqual(40,v.repeatVirtualPitch[r]);Assert.AreEqual(4,v.repeatVirtualGap[r]);
                Assert.AreEqual(0,before.transform.GetSiblingIndex());
                Assert.AreEqual(after.transform.parent.childCount-1,after.transform.GetSiblingIndex());
                Assert.IsFalse(before.gameObject.activeSelf);Assert.IsFalse(after.gameObject.activeSelf);
                var slots=Enumerable.Range(0,10).Select(i=>v.elemObjects[v.RowElem(r,i,0)]).ToArray();
                int objects=instance.GetComponentsInChildren<Transform>(true).Length;

                // Run the actual C# runtime methods on the imported proxy without
                // executing Udon or generated controller bindings in the preview scene.
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(AuiView).GetField("_started",flags).SetValue(v,true);
                typeof(AuiView).GetField("_repeatCount",flags).SetValue(v,(int[])v.repeatMax.Clone());
                typeof(AuiView).GetField("_repeatPageStart",flags).SetValue(v,new int[v.repeatMax.Length]);
                typeof(AuiView).GetField("_repeatDataCount",flags).SetValue(v,(int[])v.repeatMax.Clone());
                typeof(AuiView).GetField("_hover",flags).SetValue(v,new bool[v.sigElem.Length]);
                typeof(AuiView).GetField("_press",flags).SetValue(v,new bool[v.sigElem.Length]);
                var configure=typeof(AuiView).GetMethod("ConfigureVirtualRepeat",flags);
                var update=typeof(AuiView).GetMethod("UpdateVirtualRepeat",flags);
                Assert.IsTrue((bool)configure.Invoke(v,new object[]{r,10003,false}));
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(v.contentRect);
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);Canvas.ForceUpdateCanvases();
                Assert.AreEqual(0,v.RepeatDataIndex(r,0));Assert.AreEqual(10,v.GetRepeatCount(r));
                Assert.AreEqual(400116,LayoutUtility.GetPreferredHeight(scroll.content),.5f);
                Assert.AreEqual(400116,scroll.content.rect.height,.5f);
                scroll.content.anchoredPosition=new Vector2(0,4000);
                update.Invoke(v,new object[]{r,false,false});
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);Canvas.ForceUpdateCanvases();
                Assert.AreEqual(99,v.RepeatDataIndex(r,0));Assert.AreEqual(108,v.RepeatDataIndex(r,9));
                Assert.AreEqual(3956,before.preferredHeight,.5f);
                Assert.AreEqual(400116,scroll.content.rect.height,.5f);
                Assert.AreEqual(36,((RectTransform)slots[0].transform).rect.height,.5f);
                Assert.AreEqual(scroll.content.rect.width,((RectTransform)slots[0].transform).rect.width,.5f);
                scroll.content.anchoredPosition=new Vector2(0,400116-scroll.viewport.rect.height);
                update.Invoke(v,new object[]{r,false,false});
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);Canvas.ForceUpdateCanvases();
                Assert.AreEqual(9993,v.RepeatDataIndex(r,0));Assert.AreEqual(10002,v.RepeatDataIndex(r,9));
                Assert.IsFalse(after.gameObject.activeSelf);
                Assert.AreEqual(400116,scroll.content.rect.height,.5f);
                Assert.IsFalse((bool)configure.Invoke(v,new object[]{r,int.MaxValue,false}));
                Assert.AreEqual(10002,v.RepeatDataIndex(r,9),"Rejected count must leave previous data intact.");
                Assert.IsTrue((bool)configure.Invoke(v,new object[]{r,3,false}));
                Assert.AreEqual(3,v.GetRepeatCount(r));Assert.AreEqual(2,v.RepeatDataIndex(r,2));
                Assert.IsFalse(before.gameObject.activeSelf);Assert.IsFalse(after.gameObject.activeSelf);
                Assert.IsTrue((bool)configure.Invoke(v,new object[]{r,0,false}));
                Assert.IsTrue(v.repeatEmpty[r].activeSelf);Assert.AreEqual(-1,v.RepeatDataIndex(r,0));
                v.SetRepeatPage(r,20,1);
                Assert.AreEqual(10,v.RepeatDataIndex(r,0));Assert.AreEqual(2,v.GetRepeatPageCount(r));
                Assert.IsFalse(before.gameObject.activeSelf);Assert.IsFalse(after.gameObject.activeSelf);
                for(int i=0;i<10;i++)Assert.AreSame(slots[i],v.elemObjects[v.RowElem(r,i,0)]);
                Assert.AreEqual(objects,instance.GetComponentsInChildren<Transform>(true).Length);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void NativeMixerResponsiveRowsKeepSerializedControlIdentity()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeRuntimeDemo")),scene);
                var view=instance.GetComponentInChildren<AuiView>(true);
                Assert.AreEqual(2,view.nativeStackHosts.Length);
                var volume=view.elemSliders.Single(slider=>slider!=null&&slider.gameObject.name=="slider#volume");
                var root=(RectTransform)view.transform;
                var members=view.nativeStackItems.ToArray();
                void Resize(float width,bool volumeStacked,bool statusStacked)
                {
                    root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                    view.RefreshNativeStacks();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                    for(int i=0;i<view.nativeStackHosts.Length;i++)
                    {
                        bool narrow=view.nativeStackHosts[i].name=="panel#volumeLine"?volumeStacked:statusStacked;
                        Assert.AreEqual(narrow,view.nativeStackColumns[i].gameObject.activeSelf);
                        Assert.AreEqual(!narrow,view.nativeStackRows[i].gameObject.activeSelf);
                    }
                    CollectionAssert.AreEqual(members,view.nativeStackItems);
                    Assert.IsTrue(view.elemSliders.Contains(volume));
                    Assert.That(RuntimePrefabAudit.Inspect(instance),Is.Empty);
                }
                Resize(560,false,false);Resize(420,false,true);Resize(340,true,true);Resize(560,false,false);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void NativeLibraryFilterGridUsesLiveWidthAndPreservesButtons()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeLibraryDemo")),scene);
                var view=instance.GetComponentInChildren<AuiView>(true);
                Assert.AreEqual(1,view.nativeFitGrids.Length);
                var grid=view.nativeFitGrids[0];
                Assert.AreEqual("panel#filters",grid.name);
                var rect=view.nativeFitGridRects[0];
                var buttons=grid.GetComponentsInChildren<Button>(true);
                Assert.AreEqual(3,buttons.Length);
                var root=(RectTransform)view.transform;
                void Resize(float width,int columns)
                {
                    root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                    view.RefreshNativeFitGrids();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                    Assert.AreEqual(columns,grid.constraintCount);
                    float expected=(rect.rect.width-grid.padding.horizontal-(columns-1)*grid.spacing.x)/columns;
                    Assert.AreEqual(expected,grid.cellSize.x,.01f);
                    CollectionAssert.AreEqual(buttons,grid.GetComponentsInChildren<Button>(true));
                }
                Resize(620,3);
                Resize(360,2);
                Resize(250,1);
                Resize(720,4);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void NativeRepeatPagesReuseSlotsAndMapOnlyVisibleRows()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeLibraryDemo")),scene);
                var v=instance.GetComponentInChildren<AuiView>(true);
                int elem=Array.FindIndex(v.elemObjects,o=>o!=null&&o.name=="repeat#albums");
                int r=v.RepeatIndexForElement(elem);
                Assert.GreaterOrEqual(r,0);Assert.AreEqual(6,v.repeatMax[r]);
                var slots=Enumerable.Range(0,6).Select(i=>v.elemObjects[v.RowElem(r,i,0)]).ToArray();
                int originalObjects=instance.GetComponentsInChildren<Transform>(true).Length;

                // Execute the real runtime's C# methods on its imported proxy, without
                // starting Udon, scene services or scheduled transitions in EditMode.
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(AuiView).GetField("_started",flags).SetValue(v,true);
                typeof(AuiView).GetField("_repeatCount",flags).SetValue(v,(int[])v.repeatMax.Clone());
                typeof(AuiView).GetField("_repeatPageStart",flags).SetValue(v,new int[v.repeatMax.Length]);
                typeof(AuiView).GetField("_repeatDataCount",flags).SetValue(v,(int[])v.repeatMax.Clone());
                typeof(AuiView).GetField("_hover",flags).SetValue(v,new bool[v.sigElem.Length]);
                typeof(AuiView).GetField("_press",flags).SetValue(v,new bool[v.sigElem.Length]);

                Assert.AreEqual(0,v.SetRepeatPage(r,1003,0));Assert.AreEqual(168,v.GetRepeatPageCount(r));
                Assert.AreEqual(6,v.GetRepeatCount(r));Assert.AreEqual(5,v.RepeatDataIndex(r,5));
                Assert.IsFalse(v.repeatEmpty[r].activeSelf);
                Assert.AreEqual(12,v.SetRepeatPage(r,1003,2));Assert.AreEqual(17,v.RepeatDataIndex(r,5));
                Assert.AreEqual(1002,v.SetRepeatPage(r,1003,int.MaxValue));Assert.AreEqual(167,v.GetRepeatPage(r));
                Assert.AreEqual(1,v.GetRepeatCount(r));Assert.AreEqual(1002,v.RepeatDataIndex(r,0));Assert.AreEqual(-1,v.RepeatDataIndex(r,1));
                for(int i=0;i<6;i++)Assert.AreEqual(i==0,slots[i].activeSelf);
                Assert.AreEqual(6,v.SetRepeatPage(r,8,167));Assert.AreEqual(1,v.GetRepeatPage(r));Assert.AreEqual(2,v.GetRepeatCount(r));
                Assert.AreEqual(0,v.SetRepeatPage(r,0,100));Assert.AreEqual(1,v.GetRepeatPageCount(r));
                Assert.AreEqual(0,v.GetRepeatCount(r));Assert.IsTrue(v.repeatEmpty[r].activeSelf);Assert.AreEqual(-1,v.RepeatDataIndex(r,0));
                Assert.IsTrue(slots.All(o=>!o.activeSelf));
                Assert.AreEqual(0,v.SetRepeatPage(r,1003,-2));Assert.AreEqual(6,v.GetRepeatCount(r));
                Assert.IsFalse(v.repeatEmpty[r].activeSelf);
                // Maximum int data count cannot overflow ceil division or page offset.
                Assert.AreEqual(2147483646,v.SetRepeatPage(r,int.MaxValue,int.MaxValue));
                Assert.AreEqual(357913942,v.GetRepeatPageCount(r));Assert.AreEqual(1,v.GetRepeatCount(r));
                Assert.AreEqual(2147483646,v.RepeatDataIndex(r,0));
                v.SetRepeatCount(r,3);Assert.AreEqual(0,v.GetRepeatPage(r));Assert.AreEqual(1,v.GetRepeatPageCount(r));
                Assert.AreEqual(2,v.RepeatDataIndex(r,2));Assert.AreEqual(-1,v.RepeatDataIndex(r,3));
                Assert.AreEqual(-1,v.SetRepeatPage(-1,10,0));Assert.AreEqual(-1,v.RepeatDataIndex(r,-1));
                for(int i=0;i<6;i++)Assert.AreSame(slots[i],v.elemObjects[v.RowElem(r,i,0)]);
                Assert.AreEqual(originalObjects,instance.GetComponentsInChildren<Transform>(true).Length);
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(v.contentRect);Canvas.ForceUpdateCanvases();
                Assert.AreEqual(36,((RectTransform)slots[0].transform).rect.height,.5f);
                Assert.Greater(((RectTransform)slots[0].transform).rect.width,100f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void NativePoolReusesImportedInstancesAndNativeScrollHost()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativePoolDemo")),scene);
                var v=instance.GetComponentInChildren<AuiView>(true);
                Assert.IsFalse(v.layoutEnabled);
                Assert.AreEqual(v.elemObjects.Length,v.nativeCreateHosts.Length);
                Assert.AreEqual(v.elemObjects.Length,v.nativeCreateItems.Length);
                int pending=Array.FindIndex(v.elemObjects,o=>o!=null&&o.name=="scroll#pending");
                int completed=Array.FindIndex(v.elemObjects,o=>o!=null&&o.name=="panel#completed");
                Assert.GreaterOrEqual(pending,0);Assert.GreaterOrEqual(completed,0);
                var scroll=v.elemObjects[pending].GetComponent<ScrollRect>();
                Assert.AreSame(scroll.content,v.nativeCreateHosts[pending]);
                Assert.AreSame(v.elemObjects[completed].transform,v.nativeCreateHosts[completed]);
                int entry=Array.FindIndex(v.repeatElem,e=>v.elemObjects[e].name=="template#entry");
                int notes=v.PoolTemplate("text");
                int members=v.slotTemplate[Array.IndexOf(v.slotId,"members")];
                Assert.GreaterOrEqual(entry,0);Assert.GreaterOrEqual(notes,0);
                Assert.AreEqual(3,v.repeatMax[entry]);Assert.AreEqual(2,v.repeatMax[notes]);Assert.AreEqual(2,v.repeatMax[members]);
                foreach(int t in new[]{entry,notes,members})
                    for(int row=0;row<v.repeatMax[t];row++)
                    {
                        int e=v.InstanceElem(t,row);
                        Assert.IsFalse(v.elemObjects[e].activeSelf);
                        Assert.IsNotNull(v.nativeCreateItems[e]);
                        Assert.AreSame(v.elemObjects[v.repeatElem[t]].transform,v.elemObjects[e].transform.parent);
                    }
                // Run the real C# proxy's allocation-free tree operations in EditMode.
                // Bypass scene-service startup, generated callbacks and the Udon scheduler;
                // those require a separate ClientSim / VRChat qualification pass.
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(AuiView).GetField("_started",flags).SetValue(v,true);
                typeof(AuiView).GetField("_hover",flags).SetValue(v,new bool[v.sigElem.Length]);
                typeof(AuiView).GetField("_press",flags).SetValue(v,new bool[v.sigElem.Length]);
                typeof(AuiView).GetMethod("_AuiCreateInit",flags).Invoke(v,null);
                Assert.AreEqual(0,v.ChildCount(pending));
                Assert.IsFalse(v.IsInstanceLive(entry,-1));
                Assert.IsFalse(v.IsInstanceLive(entry,v.repeatMax[entry]));
                Assert.IsFalse(v.IsInstanceLive(v.repeatMax.Length,0));
                int a=v.CreateElement(entry,pending,-1),b=v.CreateElement(entry,pending,-1);
                Assert.IsTrue(v.IsInstanceLive(entry,0));Assert.IsTrue(v.IsInstanceLive(entry,1));
                Assert.IsFalse(v.IsInstanceLive(entry,2));
                int note=v.CreateElement(notes,pending,0);
                Assert.AreEqual(note,v.ChildAt(pending,0));Assert.AreEqual(a,v.ChildAt(pending,1));Assert.AreEqual(b,v.ChildAt(pending,2));
                Assert.AreSame(scroll.content,v.elemObjects[a].transform.parent);
                Assert.Less(v.elemObjects[note].transform.GetSiblingIndex(),v.elemObjects[a].transform.GetSiblingIndex());
                v.MoveElement(a,completed,0);Assert.AreSame(v.nativeCreateHosts[completed],v.elemObjects[a].transform.parent);
                Assert.AreEqual(2,v.ChildCount(pending));Assert.AreEqual(a,v.ChildAt(completed,0));
                int card=v.CreateElement(members,completed,-1);
                Assert.IsNotNull(v.elemChildView[card]);Assert.AreSame(v,v.elemChildView[card].parentView);
                Assert.AreEqual(210,v.nativeCreateItems[card].preferredWidth);Assert.AreEqual(40,v.nativeCreateItems[card].preferredHeight);
                v.DestroyElement(a);Assert.IsFalse(v.elemObjects[a].activeSelf);
                Assert.IsFalse(v.IsInstanceLive(entry,0));Assert.IsTrue(v.IsInstanceLive(entry,1));
                Assert.IsTrue(v.IsInstanceLive(notes,0));Assert.IsTrue(v.IsInstanceLive(members,0));
                Assert.AreEqual(a,v.CreateElement(entry,pending,-1),"Must reuse the same parked GameObject/element.");
                int c=v.CreateElement(entry,pending,-1);Assert.GreaterOrEqual(c,0);
                Assert.AreEqual(-1,v.CreateElement(entry,pending,-1));
                // A leaf or a created instance is not a valid destination.
                v.MoveElement(a,note,0);Assert.AreEqual(pending,v.ElementParent(a));
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(v.contentRect);Canvas.ForceUpdateCanvases();
                Assert.AreEqual(36,v.elemRects[a].rect.height,.5f);
                Assert.Greater(v.elemRects[a].rect.width,100);
                Assert.AreEqual(210,v.elemRects[card].rect.width,.5f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void NativeSelectFollowsActualHeaderAndReservedRows()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("NativeNavigationDemo")),scene);
                var view=instance.GetComponentInChildren<AuiView>(true);
                Assert.IsFalse(view.layoutEnabled);
                Assert.AreEqual(1,view.selectElem.Length);Assert.AreEqual(4,view.selectOptionCount[0]);Assert.AreEqual(2,view.selectOptionShown[0]);
                var header=view.elemRects[view.selectElem[0]];var popup=view.elemRects[view.selectPopupElem[0]];
                var first=view.selectOptionFirst[0];var content=view.contentRect;
                Assert.IsTrue(popup.GetComponent<LayoutElement>().ignoreLayout);Assert.IsFalse(popup.gameObject.activeSelf);
                Assert.AreSame(content,popup.parent);
                Assert.IsTrue(view.elemObjects[first].activeSelf);Assert.IsFalse(view.elemObjects[first+2].activeSelf);
                var canvas=(RectTransform)view.GetComponent<Canvas>().transform;
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(content);Canvas.ForceUpdateCanvases();
                Assert.IsTrue(view._AuiPlaceNativeSelect(0));
                float oldWidth=popup.rect.width;
                Assert.AreEqual(header.rect.width,oldWidth,.5f);
                canvas.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,canvas.rect.width+160);
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(content);Canvas.ForceUpdateCanvases();
                Assert.IsTrue(view._AuiPlaceNativeSelect(0));
                Assert.Greater(popup.rect.width,oldWidth+30);Assert.AreEqual(header.rect.width,popup.rect.width,.5f);
                // Probe the same popup geometry without running the Udon state machine in EditMode.
                popup.sizeDelta=new Vector2(popup.sizeDelta.x,4*view.selectOptionH[0]+8);
                Assert.IsTrue(view._AuiPlaceNativeSelect(0));
                Vector3 top=content.InverseTransformPoint(popup.TransformPoint(new Vector3(popup.rect.xMin,popup.rect.yMax,0)));
                Vector3 bottom=content.InverseTransformPoint(popup.TransformPoint(new Vector3(popup.rect.xMax,popup.rect.yMin,0)));
                Assert.GreaterOrEqual(top.x,content.rect.xMin+3.5f);Assert.LessOrEqual(bottom.x,content.rect.xMax-3.5f);
                Assert.LessOrEqual(top.y,content.rect.yMax-3.5f);Assert.GreaterOrEqual(bottom.y,content.rect.yMin+3.5f);
                for(int i=0;i<4;i++)
                {
                    var row=view.elemRects[first+i];Assert.AreEqual(popup.rect.width-8,row.rect.width,.5f);
                    Assert.AreEqual(view.selectOptionH[0],row.rect.height,.5f);
                }
                Assert.AreEqual(new Vector2(content.rect.width*3,content.rect.height*3),((RectTransform)popup.GetChild(0)).sizeDelta);
                Assert.IsFalse(popup.gameObject.activeSelf,"Geometry must not open or dispatch the control.");
                header.gameObject.SetActive(false);Assert.IsFalse(view._AuiPlaceNativeSelect(0));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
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

        [Test]
        public void ProceduralRuntimeUsesOriginalImagesAndPreservesSharedMaterial()
        {
            var root=Load(SamplePath("ProceduralRuntimeDemo"));
            var view=root.GetComponentInChildren<AuiView>(true);
            int small=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="button#small");
            int wide=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="button#wide");
            Assert.GreaterOrEqual(small,0);Assert.GreaterOrEqual(wide,0);
            Assert.IsTrue(view.elemProcedural[small]);Assert.IsTrue(view.elemProcedural[wide]);
            Assert.AreSame(view.elemBg[small].material,view.elemBg[wide].material);
            Assert.IsNull(view.elemBg[small].sprite);
            Assert.IsNotNull(view.elemObjects[small].GetComponent<Button>());
            var material=view.elemBg[small].material;
            view.SetMaterial(small,"");view.SetBackground(small,"Rounded8");
            Assert.AreSame(material,view.elemBg[small].material);Assert.IsNull(view.elemBg[small].sprite);
        }

        [Test]
        public void ProceduralProgressIsReadOnlyAndSharesRecipes()
        {
            var root=Load(SamplePath("ProceduralRuntimeDemo"));
            var view=root.GetComponentInChildren<AuiView>(true);
            int a=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="progress#meter");
            int b=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="progress#reference");
            Assert.GreaterOrEqual(a,0);Assert.GreaterOrEqual(b,0);
            var meter=view.elemSliders[a];var reference=view.elemSliders[b];
            foreach(int e in new[]{a,b})
            {
                var slider=view.elemSliders[e];var fill=slider.fillRect.GetComponent<Image>();
                Assert.IsFalse(slider.interactable);Assert.IsNull(slider.handleRect);
                Assert.AreSame(slider.transform,slider.fillRect.parent);
                Assert.AreEqual(Navigation.Mode.None,slider.navigation.mode);
                Assert.AreEqual(-1,view.elemSignal[e]);
                Assert.IsFalse(fill.raycastTarget);Assert.IsFalse(view.elemBg[e].raycastTarget);
                Assert.IsNull(fill.sprite);Assert.IsNull(view.elemBg[e].sprite);
                Assert.AreEqual(Image.Type.Simple,fill.type);
                Assert.AreEqual(0,slider.onValueChanged.GetPersistentEventCount());
            }
            Assert.AreSame(view.elemBg[a].material,view.elemBg[b].material);
            Assert.AreSame(meter.fillRect.GetComponent<Image>().material,reference.fillRect.GetComponent<Image>().material);
            Assert.AreEqual(.65f,reference.normalizedValue,.001f);
            meter.SetValueWithoutNotify(.25f);
            Assert.AreEqual(.25f,meter.normalizedValue,.001f);
            Assert.AreEqual(.25f,meter.fillRect.anchorMax.x,.001f);
        }

        [Test]
        public void ProceduralRuntimeTogglesKeepNativeButtonsAndIndependentParts()
        {
            var root=Load(SamplePath("ProceduralRuntimeDemo"));
            var view=root.GetComponentInChildren<AuiView>(true);
            int a=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="toggle#monitor");
            int b=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="toggle#locked");
            Assert.GreaterOrEqual(a,0);Assert.GreaterOrEqual(b,0);
            foreach(int e in new[]{a,b})
            {
                Assert.AreEqual(AuiView.KIND_TOGGLE,view.elemKind[e]);
                Assert.IsNotNull(view.elemButtons[e]);
                Assert.GreaterOrEqual(view.elemSignal[e],0);
                var box=view.elemToggleBox[e];var mark=view.elemSelectionMark[e];
                Assert.IsNotNull(box);Assert.IsNotNull(mark);
                Assert.AreSame(box.transform,mark.transform.parent);
                Assert.IsNull(box.sprite);Assert.IsNull(mark.sprite);
                Assert.AreEqual(Image.Type.Simple,box.type);Assert.AreEqual(Image.Type.Simple,mark.type);
                Assert.IsFalse(box.raycastTarget);Assert.IsFalse(mark.raycastTarget);
                Assert.IsFalse(mark.enabled,"Initial unchecked chrome; controller applies bound state at start.");
                Assert.AreEqual(18f,box.rectTransform.sizeDelta.x,.001f);
            }
            Assert.AreSame(view.elemToggleBox[a].material,view.elemToggleBox[b].material);
            Assert.AreSame(view.elemSelectionMark[a].material,view.elemSelectionMark[b].material);
        }

        [Test]
        public void ProceduralDropdownPreservesNativeOverlayAndReservedRows()
        {
            var root=Load(SamplePath("ProceduralRuntimeDemo"));
            var view=root.GetComponentInChildren<AuiView>(true);
            int header=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="select#mode");
            int select=Array.IndexOf(view.selectElem,header);
            Assert.GreaterOrEqual(header,0);Assert.GreaterOrEqual(select,0);
            int popup=view.selectPopupElem[select],first=view.selectOptionFirst[select];
            Assert.IsTrue(view.elemProcedural[header]);Assert.IsTrue(view.elemProcedural[popup]);
            Assert.AreNotSame(view.elemBg[header].material,view.elemBg[popup].material);
            Assert.IsNull(view.elemBg[popup].sprite);
            Assert.IsNotNull(view.elemObjects[popup].GetComponent<Canvas>());
            Assert.IsNotNull(view.elemObjects[popup].GetComponent<GraphicRaycaster>());
            Assert.AreEqual(4,view.selectOptionCount[select]);Assert.AreEqual(3,view.selectOptionShown[select]);
            for(int i=0;i<4;i++)
            {
                int e=first+i;
                Assert.IsTrue(view.elemProcedural[e]);Assert.IsNull(view.elemBg[e].sprite);
                Assert.IsNotNull(view.elemButtons[e]);Assert.IsNotNull(view.elemText[e]);
                Assert.IsNotNull(view.elemSelectionMark[e]);Assert.IsFalse(view.elemSelectionMark[e].raycastTarget);
                Assert.AreEqual(i==0,view.elemSelectionMark[e].enabled);
                Assert.AreSame(view.elemBg[first].material,view.elemBg[e].material);
                Assert.AreSame(view.elemSelectionMark[first].material,view.elemSelectionMark[e].material);
                Assert.AreEqual(i<3,view.elemObjects[e].activeSelf);
                Assert.IsNotNull(view.elemObjects[e].GetComponent<UnityEngine.EventSystems.EventTrigger>());
            }
        }

        [Test]
        public void ProceduralInputKeepsNativeRaycastAndSharedMaterials()
        {
            var root=Load(SamplePath("ProceduralRuntimeDemo"));
            var view=root.GetComponentInChildren<AuiView>(true);
            int a=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="input#search");
            int b=Array.FindIndex(view.elemObjects,o=>o!=null&&o.name=="input#lockedField");
            Assert.GreaterOrEqual(a,0);Assert.GreaterOrEqual(b,0);
            foreach(int e in new[]{a,b})
            {
                Assert.AreEqual(AuiView.KIND_INPUT,view.elemKind[e]);
                Assert.IsTrue(view.elemProcedural[e]);Assert.IsNull(view.elemBg[e].sprite);
                Assert.IsTrue(view.elemBg[e].raycastTarget);
                Assert.AreSame(view.elemBg[e],view.elemButtons[e].targetGraphic);
                Assert.IsNotNull(view.elemText[e]);
                Assert.IsNotNull(view.elemObjects[e].GetComponent<UnityEngine.EventSystems.EventTrigger>());
            }
            Assert.AreSame(view.elemBg[a].material,view.elemBg[b].material);
            Assert.AreEqual("Search",view.elemText[a].text);
        }

        [Test]
        public void AtmosphereVisualIterationsKeepControllerAndOptionReferences()
        {
            string path=SamplePath("AtmosphereControlsDemo");
            var source=File.ReadAllText(path);string gen=Path.ChangeExtension(path,".g.cs");
            var generated=File.ReadAllText(gen);var modified=File.GetLastWriteTimeUtc(gen);
            var asset=Load(path);
            Assert.AreEqual("AtmosphereControlsDemo Canvas",asset.GetComponentInChildren<Canvas>(true).name);
            var view=asset.GetComponentInChildren<AuiView>(true);
            Assert.AreEqual(1,view.FindSelectOptionByElement(view.selectElem[0],"value:continental"));
            Assert.AreEqual(0,view.FindSelectOptionByElement(view.selectElem[1],"value:automatic"));
            Assert.AreEqual(-1,view.FindSelectOptionByElement(view.selectElem[1],"value:continental"));
            var option=view.elemObjects[view.selectOptionFirst[0]];
            Assert.AreEqual(option.name,view.elemObjects[view.selectOptionFirst[1]].name);
            Assert.AreNotSame(option.transform.parent,view.elemObjects[view.selectOptionFirst[1]].transform.parent);
            long optionId=LocalId(option),buttonId=LocalId(option.GetComponent<Button>());
            long continentalId=LocalId(view.elemObjects[view.selectOptionFirst[0]+1]);
            var explicitOption=view.elemObjects[view.selectOptionFirst[0]+2];
            long explicitId=LocalId(explicitOption);
            Assert.AreEqual("option#maritimeOption",explicitOption.name);
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
                var label=instance.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t=>t.name=="text#aerosolLabel");
                label.color=Color.magenta;PrefabUtility.RecordPrefabInstancePropertyModifications(label);
                foreach(string changed in new[]{source.Replace("Atmosphere controls","Atmosphere controls revised").Replace("#9CC5D6","#B6E0ED"),
                    source.Replace("gap: 9","gap: 13")})
                {
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    File.WriteAllText(path,changed);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                    asset=Load(path);view=asset.GetComponentInChildren<AuiView>(true);
                    option=view.elemObjects[view.selectOptionFirst[0]];
                    Assert.AreEqual(optionId,LocalId(option));Assert.AreEqual(buttonId,LocalId(option.GetComponent<Button>()));
                    Assert.AreEqual(generated,File.ReadAllText(gen));Assert.AreEqual(modified,File.GetLastWriteTimeUtc(gen));
                    Assert.AreEqual(Color.magenta,label.color,"Scene instance override must survive visual reimport.");
                    TestContext.Progress.WriteLine("Visual import: "+clock.ElapsedMilliseconds+" ms; generated source unchanged.");
                }
                // Same-size reorder of two implicit options does not alter the controller ABI.
                // Restore the previously selected stable key, not the old integer ordinal.
                const string pair="<option value=\"automatic\">Automatic</option>\n          <option value=\"continental\">Continental</option>";
                const string swapped="<option value=\"continental\">Continental</option>\n          <option value=\"automatic\">Automatic</option>";
                Assert.IsTrue(source.Contains(pair));
                File.WriteAllText(path,source.Replace(pair,swapped));
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                asset=Load(path);view=asset.GetComponentInChildren<AuiView>(true);
                int selected=view.FindSelectOptionByElement(view.selectElem[0],"value:continental");
                Assert.AreEqual(0,selected);
                Assert.AreEqual(continentalId,LocalId(view.elemObjects[view.selectOptionFirst[0]+selected]));
                Assert.AreEqual(optionId,LocalId(view.elemObjects[view.selectOptionFirst[0]+1]));
                Assert.AreEqual(buttonId,LocalId(view.elemObjects[view.selectOptionFirst[0]+1].GetComponent<Button>()));
                Assert.AreEqual(explicitId,LocalId(view.elemObjects[view.selectOptionFirst[0]+2]));
                Assert.AreEqual(generated,File.ReadAllText(gen));
                Assert.AreEqual(Color.magenta,label.color);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                File.WriteAllText(path,source);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            }
        }

        [TestCase(.0005f)]
        [TestCase(.001f)]
        [TestCase(.002f)]
        public void AtmosphereFractionalLabelsRenderAllCharacters(float scale)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null||
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Requires graphics-enabled built-in Unity editor.");
            var scene=EditorSceneManager.NewPreviewScene();
            var old=RenderTexture.active;var target=RenderTexture.GetTemporary(1024,768,24,RenderTextureFormat.ARGB32);
            Texture2D pixels=null;
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(SamplePath("AtmosphereControlsDemo")),scene);
                var canvas=instance.GetComponentInChildren<Canvas>();canvas.transform.localScale=Vector3.one*scale;
                var label=instance.GetComponentsInChildren<TextMeshProUGUI>().Single(t=>t.name=="text#aerosolLabel");
                Assert.AreEqual(17.35f,label.fontSize,.01f);Assert.IsFalse(label.enableWordWrapping);
                Canvas.ForceUpdateCanvases();label.ForceMeshUpdate();
                Assert.GreaterOrEqual(label.rectTransform.rect.height,AuiTextMeasurer.SafeLineHeight(label));
                Assert.AreEqual(label.text.Length,label.textInfo.characterCount);
                Assert.AreEqual(label.text.Count(c=>!char.IsWhiteSpace(c)),label.textInfo.characterInfo.Take(label.textInfo.characterCount).Count(c=>c.isVisible));
                var go=new GameObject("Atmosphere text render camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                var cam=go.GetComponent<Camera>();cam.enabled=false;cam.orthographic=true;
                cam.transform.position=label.rectTransform.TransformPoint(label.rectTransform.rect.center)-Vector3.forward;
                cam.aspect=target.width/(float)target.height;
                cam.orthographicSize=Mathf.Max(label.rectTransform.rect.height*scale*.7f,label.rectTransform.rect.width*scale/(2f*cam.aspect));
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.nearClipPlane=.01f;cam.farClipPlane=3;
                canvas.worldCamera=cam;cam.targetTexture=target;
                Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=target;
                pixels=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();
                Assert.Greater(pixels.GetPixels32().Count(c=>c.r>180&&c.g>190&&c.b>190),50,"Visible TMP glyph pixels required.");
            }
            finally
            {
                RenderTexture.active=old;if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);
                EditorSceneManager.ClosePreviewScene(scene);RenderTexture.ReleaseTemporary(target);
            }
        }

        [Test]
        public void AtmosphereFixtureSeparatesVisualAndBindingCode()
        {
            var path=SamplePath("AtmosphereControlsDemo");string source=File.ReadAllText(path);
            AuiCompileResult Compile(string text)=>AuiCompiler.Compile(text,path,new AuiCompileOptions{ReadFile=_=>null});
            var cold=Compile(source);
            var visual=Compile(source.Replace("Atmosphere controls","Atmosphere controls revised").Replace("#9CC5D6","#B6E0ED"));
            var layout=Compile(source.Replace("gap: 9","gap: 13"));
            var binding=Compile(source.Replace("class=\"note\">Iteration note</text>","class=\"note\" text=\"{weatherNote}\"/>"));
            foreach(var result in new[]{cold,visual,layout,binding})Assert.IsFalse(result.HasErrors,string.Join("\n",result.Diagnostics.Items));
            Assert.AreEqual(cold.GeneratedSource,visual.GeneratedSource);Assert.AreEqual(cold.GeneratedSource,layout.GeneratedSource);
            Assert.AreNotEqual(cold.Hash,visual.Hash);Assert.AreNotEqual(cold.Hash,layout.Hash);Assert.AreNotEqual(cold.GeneratedSource,binding.GeneratedSource);
            Assert.IsTrue(cold.GeneratedSource.Contains("auiControllerSignature"));
            var a=cold.Info.Selects[0];var q=cold.Info.Selects[1];
            Assert.AreEqual(AuiAnalyzer.OptionObjectName(a.Node,a.Options[0],0),AuiAnalyzer.OptionObjectName(q.Node,q.Options[0],0));
            var inserted=Compile(source.Replace("<option value=\"continental\">Continental</option>","<option value=\"dust\">Dust</option><option value=\"continental\">Continental</option>"));
            Assert.IsFalse(inserted.HasErrors,string.Join("\n",inserted.Diagnostics.Items));
            var s=inserted.Info.Selects[0];
            Assert.AreEqual(AuiAnalyzer.OptionObjectName(a.Node,a.Options[1],1),AuiAnalyzer.OptionObjectName(s.Node,s.Options[2],2));
            Assert.AreEqual("value:continental",AuiAnalyzer.OptionIdentity(s.Node,s.Options[2],2));
            Assert.AreEqual("id:maritimeOption",AuiAnalyzer.OptionIdentity(s.Node,s.Options[3],3));
            var duplicate=Compile(source.Replace("<option value=\"continental\">Continental</option>","<option value=\"automatic\">Continental</option>"));
            Assert.IsTrue(duplicate.Diagnostics.Items.Any(d=>d.Code==AuiCodes.DuplicateId));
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
