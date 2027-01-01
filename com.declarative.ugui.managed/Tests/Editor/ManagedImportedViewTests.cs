// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Unity.Profiling;
using Armagan.AUI.Managed.Editor;
using DeclarativeUGUI.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Armagan.AUI.Managed.Tests
{
    public sealed class ManagedImportedViewTests
    {
        private static string PathFor(string name)
        {
            var paths=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/")&&p.EndsWith("/"+name+".aui",StringComparison.Ordinal)).ToArray();
            if(paths.Length==0)Assert.Ignore("Import the Managed runtime demo sample first.");
            Assert.AreEqual(1,paths.Length,"Use one installed copy of the demo.");
            return paths[0];
        }

        private static GameObject Load(string name)
        {
            string path=PathFor(name);
            var importer=(ViewImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AuiRuntimeIntegration.Managed,importer.runtimeIntegration);
            var meta=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().Single();
            Assert.IsFalse(meta.hasErrors,string.Join("\n",meta.diagnostics.Select(d=>d.ToString())));
            Assert.AreEqual("Ready",meta.preparationPhase,"Prepare the sample and resolve compiler errors first.");
            var prefab=AssetDatabase.LoadMainAssetAtPath(path) as GameObject;
            Assert.IsNotNull(prefab);
            return prefab;
        }

        private static int Element(AuiView view,string id)
        {
            int e=view.GetElement("#"+id);
            Assert.GreaterOrEqual(e,0,id);
            return e;
        }

        [TestCase("ManagedMixerDemo")]
        [TestCase("ManagedLibraryDemo")]
        [TestCase("ManagedSignalDeskDemo")]
        [TestCase("ManagedVirtualListDemo")]
        public void MainAssetContainsPersistentManagedSignals(string sample)
        {
            var prefab=Load(sample);
            var v=prefab.GetComponentInChildren<AuiView>(true);
            Assert.IsNotNull(v); Assert.IsFalse(v.layoutEnabled);
            Assert.IsNotNull(prefab.GetComponentInChildren<Canvas>(true));
            Assert.IsNotNull(prefab.GetComponentInChildren<GraphicRaycaster>(true));
            Assert.IsNull(v.lang); Assert.IsNull(v.inputPanel);
            Assert.AreEqual(v.elemObjects.Length,v.elemRects.Length);
            Assert.AreEqual(v.sigElem.Length,v.signals.Length);
            foreach(var sig in v.signals) { Assert.IsNotNull(sig); Assert.AreSame(v,sig.view); }
            for(int i=0;i<v.elemObjects.Length;i++)
            {
                var button=v.elemButtons[i];
                if(button!=null&&v.elemSignal[i]>=0)
                {
                    var signal=v.signals[v.elemSignal[i]];
                    Assert.IsTrue(Enumerable.Range(0,button.onClick.GetPersistentEventCount()).Any(k=>
                        button.onClick.GetPersistentTarget(k)==signal&&button.onClick.GetPersistentMethodName(k)=="_Click"),button.name);
                }
            }
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(System.IO.Path.ChangeExtension(PathFor(sample),".prefab")));
            Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(System.IO.Path.ChangeExtension(PathFor(sample),".asset")));
        }

        [Test]
        public void AudioRackNestedNativeComponentMeasuresLiveCaption()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load("ManagedAudioRack"),scene);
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
        public void MixerUsesImportedControllerAndButtonEvents()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var root=(GameObject)PrefabUtility.InstantiatePrefab(Load("ManagedMixerDemo"),scene);
                var v=root.GetComponentInChildren<AuiView>(true);
                v.EnsureStarted();
                int mute=Element(v,"mute"),ping=Element(v,"ping"),status=Element(v,"status"),volume=Element(v,"volume");
                Assert.AreEqual("Ready",v.GetText(status));
                Assert.AreEqual(35f,v.elemSliders[volume].value,.01f);
                v.elemSliders[volume].value=60;
                Assert.AreEqual("volume 60",v.GetText(status));
                v.elemButtons[mute].onClick.Invoke();
                Assert.IsTrue(v.GetToggle(mute)); Assert.IsFalse(v.elemButtons[ping].interactable);
                Assert.AreEqual("muted",v.GetText(status));
                v.elemButtons[ping].onClick.Invoke();
                Assert.AreEqual("muted",v.GetText(status));
                v.elemButtons[mute].onClick.Invoke();
                v.elemButtons[ping].onClick.Invoke();
                Assert.AreEqual("ping",v.GetText(status));
                v.elemButtons[Element(v,"add")].onClick.Invoke();
                Assert.AreEqual("3 rows",v.GetText(status));
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(v.contentRect);
                Assert.Greater(v.elemSliders[volume].GetComponent<RectTransform>().rect.width,100f);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [UnityTest]
        public IEnumerator MixerResponsiveRowsFollowLiveWidthAndKeepValueBindings()
        {
            Load("ManagedMixerDemo");
            yield return new EnterPlayMode();
            var root=UnityEngine.Object.Instantiate(Load("ManagedMixerDemo"));
            try
            {
                var view=root.GetComponentInChildren<AuiView>(true);
                yield return null;
                view.EnsureStarted();
                Assert.AreEqual(2,view.nativeStackHosts.Length);
                int volume=Element(view,"volume"),status=Element(view,"status");
                var slider=view.elemSliders[volume];
                var items=view.nativeStackItems.ToArray();
                var rect=(RectTransform)view.transform;
                void Check(bool volumeStacked,bool statusStacked)
                {
                    for(int i=0;i<view.nativeStackHosts.Length;i++)
                    {
                        bool narrow=view.nativeStackHosts[i].name=="panel#volumeLine"?volumeStacked:statusStacked;
                        Assert.AreEqual(narrow,view.nativeStackColumns[i].gameObject.activeSelf);
                        Assert.AreEqual(!narrow,view.nativeStackRows[i].gameObject.activeSelf);
                    }
                    CollectionAssert.AreEqual(items,view.nativeStackItems);
                    Assert.AreSame(slider,view.elemSliders[volume]);
                }
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,560);
                yield return null;yield return null;yield return null;
                Check(false,false);
                slider.value=61;Assert.AreEqual("volume 61",view.GetText(status));
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,420);
                yield return null;yield return null;yield return null;
                Check(false,true);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,340);
                yield return null;yield return null;yield return null;
                Check(true,true);
                Assert.AreEqual(61,slider.value,.01f);
                slider.value=72;Assert.AreEqual("volume 72",view.GetText(status));
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,560);
                yield return null;yield return null;yield return null;
                Check(false,false);
                Assert.AreEqual(72,slider.value,.01f);
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SelectTooltipClampsAndDismissesBeforeDropdownTakesInput()
        {
            Load("ManagedMixerDemo");
            yield return new EnterPlayMode();
            var root=UnityEngine.Object.Instantiate(Load("ManagedMixerDemo"));
            try
            {
                var view=root.GetComponentInChildren<AuiView>(true);
                yield return null;
                view.EnsureStarted();
                int header=Element(view,"routing"), tipIndex=Element(view,"routingTip");
                int select=Array.IndexOf(view.selectElem,header);
                Assert.GreaterOrEqual(select,0);
                int id=view.elemSignal[header];
                Assert.AreEqual(tipIndex,view.tooltipElem[id]);
                var signal=view.signals[id];
                var tip=view.elemObjects[tipIndex];
                var popup=view.elemObjects[view.selectPopupElem[select]];
                var tc=tip.GetComponent<Canvas>();var pc=popup.GetComponent<Canvas>();
                Assert.IsTrue(tc.overrideSorting);Assert.IsTrue(pc.overrideSorting);
                Assert.AreEqual(90,tc.sortingOrder);Assert.AreEqual(100,pc.sortingOrder);
                Assert.IsFalse(tip.activeSelf);Assert.IsFalse(popup.activeSelf);
                Assert.IsFalse(tip.GetComponent<CanvasGroup>().blocksRaycasts);
                Assert.IsNull(tip.GetComponent<GraphicRaycaster>());
                Assert.IsNotNull(popup.GetComponent<GraphicRaycaster>());
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                void WithinView(GameObject overlay)
                {
                    var corners=new Vector3[4];
                    ((RectTransform)overlay.transform).GetWorldCorners(corners);
                    var bounds=view.contentRect.rect;
                    foreach(var corner in corners)
                    {
                        var p=view.contentRect.InverseTransformPoint(corner);
                        Assert.That(p.x,Is.InRange(bounds.xMin-.1f,bounds.xMax+.1f));
                        Assert.That(p.y,Is.InRange(bounds.yMin-.1f,bounds.yMax+.1f));
                    }
                }
                signal._Enter();
                Assert.IsFalse(tip.activeSelf,"The delay must not be skipped.");
                yield return new WaitForSeconds(.2f);
                Assert.IsTrue(tip.activeSelf);
                WithinView(tip);
                signal._Down();
                Assert.IsFalse(tip.activeSelf);
                signal._Up();
                view.elemButtons[header].onClick.Invoke();
                Assert.IsTrue(popup.activeSelf);
                Assert.IsFalse(tip.activeSelf);
                signal._Enter();
                yield return new WaitForSeconds(.25f);
                Assert.IsFalse(tip.activeSelf,"An open dropdown suppresses its own tooltip.");
                Assert.IsTrue(popup.activeSelf);
                WithinView(popup);
                int first=view.selectOptionFirst[select];
                Assert.AreEqual(4,view.selectOptionCount[select]);
                Assert.IsFalse(view.elemObjects[first+2].activeSelf);
                view.elemButtons[first+1].onClick.Invoke();
                Assert.AreEqual(1,view.GetSelect(select));
                Assert.IsFalse(popup.activeSelf);
                Assert.IsFalse(tip.activeSelf);
                view.elemButtons[header].onClick.Invoke();
                Assert.IsTrue(popup.activeSelf);
                popup.transform.GetChild(0).GetComponent<Button>().onClick.Invoke();
                Assert.IsFalse(popup.activeSelf,"Outside-click scrim dismisses the popup.");
                signal._Exit();signal._Enter();
                yield return new WaitForSeconds(.2f);
                Assert.IsTrue(tip.activeSelf);
                signal._Exit();
                Assert.IsFalse(tip.activeSelf,"Pointer exit dismisses the tooltip.");
                signal._Enter();signal._Exit();
                yield return new WaitForSeconds(.2f);
                Assert.IsFalse(tip.activeSelf,"A stale delayed hover must not reopen the tooltip.");
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator MixerTextAndColorInputUsePreparedAssetInPlayMode()
        {
            Load("ManagedMixerDemo");
            yield return new EnterPlayMode();
            var root = UnityEngine.Object.Instantiate(Load("ManagedMixerDemo"));
            GameObject eventRoot = null;
            if (EventSystem.current == null)
                eventRoot = new GameObject("Test EventSystem", typeof(EventSystem));
            try
            {
                var view = root.GetComponentInChildren<AuiView>(true);
                yield return null;
                view.EnsureStarted();
                int input = Element(view, "statusInput"), status = Element(view, "status");
                Assert.IsNull(view.inputPanel);
                Assert.IsTrue(view.elemProcedural[input]);
                Assert.IsNull(view.elemBg[input].sprite);
                int signal=view.elemSignal[input];
                Assert.IsFalse(view.IsSelected(signal));
                view.elemButtons[input].onClick.Invoke();
                Assert.IsTrue(view.IsSelected(signal));
                var field = root.GetComponentInChildren<TMP_InputField>(true);
                Assert.IsNotNull(field);
                Assert.AreEqual(16, field.characterLimit);
                Assert.AreEqual("Ready", field.text);
                Assert.AreSame(field.gameObject, EventSystem.current.currentSelectedGameObject);
                field.SetTextWithoutNotify("0123456789abcdefgh");
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("0123456789abcdef", view.GetText(status));
                Assert.IsFalse(view.IsSelected(signal));
                yield return null;
                view.elemButtons[input].onClick.Invoke();
                field = root.GetComponentInChildren<TMP_InputField>(true);
                Assert.AreEqual("0123456789abcdef", field.text);
                field.SetTextWithoutNotify("Cancelled");
                view.inputPanel.Cancel();
                Assert.IsFalse(view.IsSelected(signal));
                Assert.AreEqual("0123456789abcdef", view.GetText(status));
                yield return null;
                view.elemButtons[input].onClick.Invoke();
                field = root.GetComponentInChildren<TMP_InputField>(true);
                field.SetTextWithoutNotify("");
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("", view.GetText(status));
                Assert.AreEqual("Enter status", view.GetText(input));
                view._Retranslate();
                Assert.AreEqual("Enter status", view.GetText(input));
                yield return null;
                view.elemButtons[input].onClick.Invoke();
                field = root.GetComponentInChildren<TMP_InputField>(true);
                field.SetTextWithoutNotify("stale edit");
                view.elemButtons[Element(view,"ping")].onClick.Invoke();
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("ping",view.GetText(status));
                Assert.IsFalse(view.IsSelected(signal));
                yield return null;
                view.SetEnabledElem(input,false);
                view.OpenInput(input);
                Assert.IsFalse(view.IsSelected(signal));
                view.SetEnabledElem(input,true);

                int accent = Element(view, "accentPicker");
                var picker = view.GetColorPicker(accent);
                Assert.IsNotNull(picker);
                Assert.IsEmpty(picker.GetComponentsInChildren<Slider>(true));
                Assert.IsEmpty(picker.GetComponentsInChildren<EventTrigger>(true));
                // Give the real world-space canvas an event camera for coordinate conversion.
                var cameraObject = new GameObject("Test UI camera",typeof(Camera));
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 1f;
                camera.transform.position = view.transform.position - Vector3.forward * 2f;
                try
                {
                    var canvas = view.GetComponent<Canvas>();
                    canvas.worldCamera = camera;
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.contentRect);
                    var raycaster = view.GetComponent<GraphicRaycaster>();
                    var raycast = new RaycastResult { module = raycaster };
                    var pointer = new PointerEventData(EventSystem.current) {
                        button = PointerEventData.InputButton.Left, pointerId = -1,
                        pointerCurrentRaycast = raycast, pointerPressRaycast = raycast
                    };
                    Vector2 ScreenPoint(RectTransform rect, float x, float y)
                    {
                        var bounds = rect.rect;
                        return RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(
                            new Vector3(Mathf.LerpUnclamped(bounds.xMin,bounds.xMax,x),
                                        Mathf.LerpUnclamped(bounds.yMin,bounds.yMax,y),0)));
                    }

                    view.SetColorPicker(accent,Color.red);
                    pointer.position = ScreenPoint(picker.square,.63f,.413f);
                    ExecuteEvents.Execute(picker.gameObject,pointer,ExecuteEvents.pointerEnterHandler);
                    Assert.IsTrue(picker.squareHover.gameObject.activeSelf);
                    Assert.AreSame(picker.gameObject,ExecuteEvents.ExecuteHierarchy(picker.squareBase.gameObject,pointer,ExecuteEvents.pointerDownHandler));
                    Assert.AreEqual(accent,view.colorResultElem);
                    Assert.IsFalse(view.colorResultFinal);
                    var chosen = picker.GetColor();
                    Assert.AreEqual(.1f+.9f*.413f,chosen.r,.003f);
                    Assert.AreEqual(chosen.r*(1f-.63f),chosen.g,.003f);
                    Assert.AreEqual(chosen,(Color)view.GetType().GetProperty("Accent").GetValue(view));

                    pointer.position = ScreenPoint(picker.square,1.2f,.8f);
                    ExecuteEvents.Execute(picker.gameObject,pointer,ExecuteEvents.dragHandler);
                    Assert.AreEqual(.82f,picker.GetColor().r,.003f);
                    Assert.AreEqual(0f,picker.GetColor().g,.003f);
                    ExecuteEvents.Execute(picker.gameObject,pointer,ExecuteEvents.pointerUpHandler);
                    Assert.IsTrue(view.colorResultFinal);
                    Assert.AreEqual(1f,picker.squareCursor.anchorMin.x,.003f);
                    Assert.AreEqual(.8f,picker.squareCursor.anchorMin.y,.003f);

                    // Disabled picker cannot start another edit.
                    view.SetEnabledElem(accent,false);
                    chosen = picker.GetColor();
                    pointer.position = ScreenPoint(picker.square,.2f,.2f);
                    ExecuteEvents.Execute(picker.gameObject,pointer,ExecuteEvents.pointerDownHandler);
                    Assert.AreEqual(chosen,picker.GetColor());
                }
                finally { UnityEngine.Object.Destroy(cameraObject); }
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
                if (eventRoot != null) UnityEngine.Object.Destroy(eventRoot);
            }
            yield return new ExitPlayMode();
        }

        // Explicit workload: run with the Unity Profiler recording, Deep Profile off.
        // Each synchronous operation has its own marker; no marker crosses a yield.
        [UnityTest, Explicit("Capture manually in a licensed Unity project with Profiler recording.")]
        public IEnumerator SignalDeskPerformanceTrace()
        {
            Load("ManagedSignalDeskDemo");
            yield return new EnterPlayMode();
            var root=UnityEngine.Object.Instantiate(Load("ManagedSignalDeskDemo"));
            try
            {
                var view=root.GetComponentInChildren<AuiView>(true);
                yield return null;view.EnsureStarted();
                int E(string id)=>Element(view,id);
                var gain=view.elemSliders[E("footerGain")];
                var seek=view.elemSliders[E("seekTrack")];
                var rect=(RectTransform)view.transform;
                var navigate=view.elemButtons[E("playerNav")];
                var library=view.elemButtons[E("libraryNav")];
                var discover=view.elemButtons[E("discoverNav")];
                var disclosure=view.elemButtons[E("infoHeader")];
                var reduce=view.elemButtons[E("motionPreference")];
                var favorite=view.elemButtons[E("favoriteTracks")];
                var all=view.elemButtons[E("allTracks")];
                var idleMarker=new ProfilerMarker("DuGUI.Trace.IdleFrame");
                var bindingMarker=new ProfilerMarker("DuGUI.Trace.BindingBurst");
                var stableMarker=new ProfilerMarker("DuGUI.Trace.StableTextWrites");
                var pageMarker=new ProfilerMarker("DuGUI.Trace.Navigation");
                var resizeMarker=new ProfilerMarker("DuGUI.Trace.Resize");
                var disclosureMarker=new ProfilerMarker("DuGUI.Trace.Disclosure");
                var filterMarker=new ProfilerMarker("DuGUI.Trace.RepeatFilter");
                var reducedMarker=new ProfilerMarker("DuGUI.Trace.ReduceMotion");
                for(int i=0;i<60;i++){using(idleMarker.Auto()){}yield return null;}
                // Exercise no-op text writes separately from changing controls.
                // Resolve and snapshot once so selector/array allocations are not
                // included in the stable-write sample.
                int caption=E("footerTransport_caption");
                string stableText=view.GetText(caption);
                for(int i=0;i<120;i++)
                {
                    using(stableMarker.Auto())view.SetElemText(caption,stableText);
                    yield return null;
                }
                using(pageMarker.Auto())navigate.onClick.Invoke();
                yield return new WaitForSeconds(.4f);
                Assert.AreEqual(2,view.GetPage(0));
                for(int i=0;i<120;i++)
                {
                    using(bindingMarker.Auto())
                    {
                        gain.value=(i%100)/100f;
                        seek.value=((i*3)%100)/100f;
                    }
                    yield return null;
                }
                for(int i=0;i<4;i++)
                {
                    using(resizeMarker.Auto())rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,i%2==0?520:780);
                    yield return null;yield return null;yield return null;
                    using(disclosureMarker.Auto())disclosure.onClick.Invoke();
                    yield return new WaitForSeconds(.28f);
                }
                using(pageMarker.Auto())library.onClick.Invoke();
                yield return new WaitForSeconds(.4f);
                for(int i=0;i<10;i++)
                {
                    using(filterMarker.Auto()){favorite.onClick.Invoke();all.onClick.Invoke();}
                    yield return null;
                }
                using(reducedMarker.Auto())reduce.onClick.Invoke();
                Assert.IsTrue(view.IsReducedMotion());
                for(int i=0;i<4;i++)
                {
                    using(pageMarker.Auto())discover.onClick.Invoke();
                    yield return null;
                    using(pageMarker.Auto())navigate.onClick.Invoke();
                    yield return null;
                }
                Assert.AreEqual(2,view.GetPage(0));
                for(int i=0;i<60;i++){using(idleMarker.Auto()){}yield return null;}
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SignalDeskCompactWorkspaceScrollsAndKeepsTransportControls()
        {
            Load("ManagedSignalDeskDemo");
            yield return new EnterPlayMode();
            var root=UnityEngine.Object.Instantiate(Load("ManagedSignalDeskDemo"));
            try
            {
                var view=root.GetComponentInChildren<AuiView>(true);
                yield return null;
                view.EnsureStarted();
                int E(string id)=>Element(view,id);
                var rect=(RectTransform)view.transform;
                var gain=view.elemSliders[E("footerGain")];
                var play=view.elemButtons[E("footerTransport")];
                var items=view.nativeStackItems.ToArray();
                int Stack(string id)=>Array.IndexOf(view.nativeStackHosts,view.elemRects[E(id)]);
                void Mode(string id,bool narrow)
                {
                    int index=Stack(id);
                    Assert.GreaterOrEqual(index,0,id);
                    Assert.AreEqual(narrow,view.nativeStackColumns[index].gameObject.activeSelf,id);
                    Assert.AreEqual(!narrow,view.nativeStackRows[index].gameObject.activeSelf,id);
                }
                void Size(float width,float height)
                {
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
                }
                Size(780,580);
                yield return null;yield return null;yield return null;
                Mode("heroRow",false);Mode("transport",false);
                gain.value=.42f;
                Size(520,500);
                yield return null;yield return null;yield return null;
                Mode("heroRow",true);Mode("transport",true);
                var discover=view.elemObjects[E("discoverScroll")].GetComponent<ScrollRect>();
                Assert.NotNull(discover);
                Assert.Greater(discover.content.rect.height,discover.viewport.rect.height);
                view.elemButtons[E("playerNav")].onClick.Invoke();
                yield return new WaitForSeconds(.4f);
                yield return null;yield return null;
                Mode("playerHero",true);
                var player=view.elemObjects[E("playerScroll")].GetComponent<ScrollRect>();
                Assert.NotNull(player);
                Assert.Greater(player.content.rect.height,player.viewport.rect.height);
                Assert.AreEqual(.42f,view.elemSliders[E("gain")].value,.01f);
                play.onClick.Invoke();
                Assert.AreEqual("Pause",view.GetText(E("playerTransport_caption")));
                Size(780,580);
                yield return null;yield return null;yield return null;
                Mode("playerHero",false);Mode("transport",false);
                Assert.AreSame(gain,view.elemSliders[E("footerGain")]);
                Assert.AreSame(play,view.elemButtons[E("footerTransport")]);
                CollectionAssert.AreEqual(items,view.nativeStackItems);
                Assert.AreEqual(2,view.GetPage(0));
                Assert.AreEqual(.42f,gain.value,.01f);
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SignalDeskSharesTransportStateAndContextAcrossImportedPages()
        {
            Load("ManagedSignalDeskDemo");
            yield return new EnterPlayMode();
            var root = UnityEngine.Object.Instantiate(Load("ManagedSignalDeskDemo"));
            try
            {
                var view = root.GetComponentInChildren<AuiView>(true);
                yield return null;
                view.EnsureStarted();
                int E(string id) => Element(view, id);
                void Click(string id) => view.elemButtons[E(id)].onClick.Invoke();
                var footerGain = view.elemSliders[E("footerGain")];
                var playerGain = view.elemSliders[E("gain")];
                Assert.AreEqual(.65f, footerGain.value, .01f);
                Click("playerNav");
                yield return new WaitForSeconds(.35f);
                Assert.AreEqual(2, view.GetPage(0));
                footerGain.value = .32f;
                Assert.AreEqual(.32f, playerGain.value, .01f);
                playerGain.value = .78f;
                Assert.AreEqual(.78f, footerGain.value, .01f);
                view.elemSliders[E("seekTrack")].value = .5f;
                Assert.AreEqual(.5f, view.elemSliders[E("transportProgress")].value, .01f);
                Assert.AreEqual("First Light", view.GetText(E("playerCover_coverCaption")));
                Click("footerTransport");
                Assert.AreEqual("Pause", view.GetText(E("playerTransport_caption")));
                Click("playerTransport");
                Assert.AreEqual("Play", view.GetText(E("footerTransport_caption")));

                Click("infoHeader");
                yield return null;
                Click("infoHeader");
                yield return new WaitForSeconds(.28f);
                Assert.IsFalse(view.elemObjects[E("infoBody")].activeSelf);
                Click("infoHeader");
                yield return null;
                Click("motionPreference");
                Assert.IsTrue(view.IsReducedMotion());
                Assert.IsTrue(view.elemObjects[E("infoBody")].activeSelf);

                Click("libraryNav");
                Assert.AreEqual(1, view.GetPage(0));
                int repeat = view.RepeatIndexForElement(E("tracks"));
                int row0 = view.RowElem(repeat, 0, 0);
                int moreOffset = E("trackMore") - row0;
                int row1More = view.RowElem(repeat, 1, moreOffset);
                var physicalFirst = view.elemObjects[row0];
                view.elemButtons[row1More].onClick.Invoke();
                Assert.AreEqual(0, view.TopModal());
                Assert.AreEqual("Harbour Lines", view.GetText(E("contextTrackTitle")));
                Click("moreOptions");
                Assert.AreEqual(1, view.TopModal());
                Assert.IsTrue(view.Back());
                Assert.AreEqual(0, view.TopModal());
                Click("moreOptions");
                Click("trackTools_apply");
                Assert.AreEqual(-1, view.TopModal());
                Assert.IsTrue(view.elemObjects[E("notification")].activeSelf);
                StringAssert.Contains("Saved Harbour Lines", view.GetText(E("noticeMessage")));
                Click("favoriteTracks");
                Assert.AreEqual(1, view.GetRepeatCount(repeat));
                Assert.AreSame(physicalFirst, view.elemObjects[view.RowElem(repeat, 0, 0)]);
                Click("trackMore");
                Assert.AreEqual("Harbour Lines", view.GetText(E("contextTrackTitle")));
                Assert.IsTrue(view.Back());
                Click("allTracks");
                Assert.AreEqual(3, view.GetRepeatCount(repeat));
                Click("back");
                Assert.AreEqual(2, view.GetPage(0));
                Click("forward");
                Assert.AreEqual(1, view.GetPage(0));
                yield return new WaitForSeconds(3.3f);
                Assert.IsFalse(view.elemObjects[E("notification")].activeSelf,
                    "Reduced motion must not disable the timed notice's typed dismissal.");
            }
            finally { UnityEngine.Object.Destroy(root); }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator DynamicSelectLabelPopulationKeepsSelectionAndCapacity()
        {
            Load("ManagedMixerDemo");
            yield return new EnterPlayMode();
            var root=UnityEngine.Object.Instantiate(Load("ManagedMixerDemo"));
            try
            {
                var view=root.GetComponentInChildren<AuiView>(true);
                yield return null;view.EnsureStarted();view.SetReducedMotion(true);
                int header=Element(view,"routing"),select=Array.IndexOf(view.selectElem,header);
                Assert.GreaterOrEqual(select,0);
                int first=view.selectOptionFirst[select],capacity=view.selectOptionCount[select];
                Assert.AreEqual(4,capacity);
                var rows=Enumerable.Range(first,capacity).Select(i=>view.elemObjects[i]).ToArray();
                void Check(int count,int chosen,string label)
                {
                    Assert.AreEqual(chosen,view.GetSelect(select));
                    Assert.AreEqual(label,view.GetText(header));
                    for(int i=0;i<capacity;i++)
                    {
                        Assert.AreSame(rows[i],view.elemObjects[first+i]);
                        Assert.AreEqual(i<count,rows[i].activeSelf);
                        int id=view.elemSignal[first+i];
                        Assert.GreaterOrEqual(id,0);
                        Assert.AreEqual(i<count&&i==chosen,view.IsSelected(id));
                        if(view.elemSelectionMark!=null&&view.elemSelectionMark[first+i]!=null)
                            Assert.AreEqual(i<count&&i==chosen,view.elemSelectionMark[first+i].enabled);
                    }
                }
                view.SetSelect(select,0);
                for(int i=0;i<capacity;i++)view.SetSelectOptionLabel(select,i,"Route "+i);
                Check(2,0,"Route 0");
                view.SetSelectOptionLabel(select,1,"Secondary");
                Check(2,0,"Route 0");
                view.SetSelectOptionCount(select,capacity);
                view.SetSelect(select,3);Check(4,3,"Route 3");
                view.SetSelectOptionLabel(select,3,"Updated");Check(4,3,"Updated");
                view.SetSelectOptionCount(select,2);Check(2,1,"Secondary");
                view.SetSelectOptionCount(select,0);Check(0,0,"");
                view.SetSelectOptionLabel(select,0,"Reopened");Check(0,0,"");
                view.SetSelectOptionCount(select,4);Check(4,0,"Reopened");
                for(int i=0;i<20;i++)view.SetSelectOptionLabel(select,0,"Reopened");
                Check(4,0,"Reopened");
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return new ExitPlayMode();
        }

        [UnityTest, Explicit("Record CPU Timeline, UI and GC.Alloc in a licensed Unity project.")]
        public IEnumerator DataRefreshPerformanceTrace()
        {
            Load("ManagedLibraryDemo");Load("ManagedVirtualListDemo");Load("ManagedMixerDemo");
            yield return new EnterPlayMode();
            var library=UnityEngine.Object.Instantiate(Load("ManagedLibraryDemo"));
            var tracks=UnityEngine.Object.Instantiate(Load("ManagedVirtualListDemo"));
            var mixer=UnityEngine.Object.Instantiate(Load("ManagedMixerDemo"));
            try
            {
                yield return null;
                var v=library.GetComponentInChildren<AuiView>(true);
                var vv=tracks.GetComponentInChildren<AuiView>(true);
                var m=mixer.GetComponentInChildren<AuiView>(true);
                v.EnsureStarted();vv.EnsureStarted();m.EnsureStarted();
                int r=v.RepeatIndexForElement(Element(v,"albums"));
                int vr=vv.RepeatIndexForElement(Element(vv,"tracks"));
                int select=Array.IndexOf(m.selectElem,Element(m,"routing"));
                Assert.GreaterOrEqual(select,0);
                var next=v.elemButtons[Element(v,"next")];var previous=v.elemButtons[Element(v,"previous")];
                var row=v.elemObjects[v.RowElem(r,0,0)];var virtualRow=vv.elemObjects[vv.RowElem(vr,0,0)];
                var labels=new[]{"Left","Right","Center","Surround"};
                var stable=new ProfilerMarker("DuGUI.Trace.Data.StablePage");
                var paged=new ProfilerMarker("DuGUI.Trace.Data.RemappedPage");
                var sameWindow=new ProfilerMarker("DuGUI.Trace.Data.StableVirtualWindow");
                var virtualJump=new ProfilerMarker("DuGUI.Trace.Data.VirtualJump");
                var optionLabels=new ProfilerMarker("DuGUI.Trace.Data.OptionLabels");
                var optionResize=new ProfilerMarker("DuGUI.Trace.Data.OptionResize");
                for(int i=0;i<30;i++)yield return null;
                for(int i=0;i<120;i++)
                {
                    using(stable.Auto())v.SetRepeatPage(r,1003,0);
                    yield return null;
                }
                Assert.AreEqual(0,v.RepeatDataIndex(r,0));
                for(int i=0;i<120;i++)
                {
                    using(paged.Auto()){if(i%2==0)next.onClick.Invoke();else previous.onClick.Invoke();}
                    yield return null;
                }
                Assert.AreEqual(0,v.RepeatDataIndex(r,0));Assert.AreSame(row,v.elemObjects[v.RowElem(r,0,0)]);
                for(int i=0;i<120;i++)
                {
                    using(sameWindow.Auto())vv.ScrollVirtualRepeatTo(vr,0);
                    yield return null;
                }
                for(int i=0;i<120;i++)
                {
                    using(virtualJump.Auto())vv.ScrollVirtualRepeatTo(vr,i%2==0?5000:0);
                    yield return null;
                }
                Assert.AreEqual(0,vv.RepeatDataIndex(vr,0));Assert.AreSame(virtualRow,vv.elemObjects[vv.RowElem(vr,0,0)]);
                m.SetSelectOptionCount(select,4);
                for(int i=0;i<120;i++)
                {
                    using(optionLabels.Auto())
                        for(int j=0;j<labels.Length;j++)m.SetSelectOptionLabel(select,j,labels[(j+i)%labels.Length]);
                    yield return null;
                }
                for(int i=0;i<120;i++)
                {
                    using(optionResize.Auto())m.SetSelectOptionCount(select,i%2==0?0:4);
                    yield return null;
                }
                Assert.AreEqual(0,m.GetSelect(select));
            }
            finally
            {
                UnityEngine.Object.Destroy(library);UnityEngine.Object.Destroy(tracks);UnityEngine.Object.Destroy(mixer);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator CataloguePagesAndVirtualWindowReuseImportedRows()
        {
            Load("ManagedLibraryDemo");
            Load("ManagedVirtualListDemo");
            yield return new EnterPlayMode();
            var root = UnityEngine.Object.Instantiate(Load("ManagedLibraryDemo"));
            var virtualRoot = UnityEngine.Object.Instantiate(Load("ManagedVirtualListDemo"));
            GameObject eventRoot = null;
            if (EventSystem.current == null)
                eventRoot = new GameObject("Test EventSystem", typeof(EventSystem));
            try
            {
                var v = root.GetComponentInChildren<AuiView>(true);
                var vv = virtualRoot.GetComponentInChildren<AuiView>(true);
                yield return null;
                v.EnsureStarted();
                vv.EnsureStarted();
                int r = v.RepeatIndexForElement(Element(v,"albums"));
                var row = v.elemObjects[v.RowElem(r,0,0)];
                Assert.AreEqual(168,v.GetRepeatPageCount(r));
                v.elemButtons[Element(v,"next")].onClick.Invoke();
                Assert.AreEqual(6,v.RepeatDataIndex(r,0));
                Assert.AreSame(row,v.elemObjects[v.RowElem(r,0,0)]);
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(row,pointer,ExecuteEvents.pointerClickHandler);
                StringAssert.Contains("10006",v.GetText(Element(v,"selection")));

                int title = -1;
                for (int offset=0; offset<v.repeatStride[r]; offset++)
                {
                    int e = v.RowElem(r,0,offset);
                    if (v.elemKind[e] == AuiView.KIND_INPUT) { title=e; break; }
                }
                Assert.GreaterOrEqual(title,0);
                v.elemButtons[title].onClick.Invoke();
                var field = root.GetComponentInChildren<TMP_InputField>(true);
                Assert.IsNotNull(field);
                Assert.AreEqual("Album 10006",field.text);
                field.SetTextWithoutNotify("stale album title");
                // Deliberately rebind without waiting for LateUpdate.
                v.elemButtons[Element(v,"next")].onClick.Invoke();
                Assert.AreEqual(12,v.RepeatDataIndex(r,0));
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("Album 10012",v.GetText(title));
                StringAssert.DoesNotContain("Renamed",v.GetText(Element(v,"selection")));
                yield return null;

                v.elemButtons[title].onClick.Invoke();
                field = root.GetComponentInChildren<TMP_InputField>(true);
                field.SetTextWithoutNotify("New album title");
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("New album title",v.GetText(title));
                StringAssert.Contains("Renamed album 10012",v.GetText(Element(v,"selection")));
                v.elemButtons[Element(v,"previous")].onClick.Invoke();
                Assert.AreEqual("Album 10006",v.GetText(title));
                v.elemButtons[Element(v,"next")].onClick.Invoke();
                Assert.AreEqual("New album title",v.GetText(title));

                // Same page and unrelated retirement preserve the pending edit.
                // Replacing the very same slot must reject a late submit.
                yield return null;
                v.elemButtons[title].onClick.Invoke();
                field=root.GetComponentInChildren<TMP_InputField>(true);
                Assert.IsNotNull(field);
                v.SetRepeatPage(r,1003,v.GetRepeatPage(r));
                v.InvalidateRepeatRows(r,1,1);
                field.SetTextWithoutNotify("Accepted stable edit");
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("Accepted stable edit",v.GetText(title));
                yield return null;
                v.elemButtons[title].onClick.Invoke();
                field=root.GetComponentInChildren<TMP_InputField>(true);
                Assert.IsNotNull(field);
                field.SetTextWithoutNotify("Stale same-index edit");
                v.InvalidateRepeatRows(r,0,1);
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("Accepted stable edit",v.GetText(title));
                Assert.AreEqual(12,v.RepeatDataIndex(r,0));
                yield return null;

                int vr = vv.RepeatIndexForElement(Element(vv,"tracks"));
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(vv.contentRect);
                var scroll = vv.repeatVirtualScroll[vr];
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                var before = vv.elemObjects[vv.RowElem(vr,0,0)];
                var signal = before.GetComponent<AuiSignal>();
                Assert.IsNotNull(signal);
                Assert.IsTrue(signal.pointerEvents,"The virtual row has authored hover/press styles.");
                Assert.IsNull(before.GetComponent<EventTrigger>(),"EventTrigger swallows unrelated scroll/drag events.");
                Assert.AreSame(scroll.gameObject,ExecuteEvents.GetEventHandler<IScrollHandler>(before));
                Assert.AreSame(scroll.gameObject,ExecuteEvents.GetEventHandler<IBeginDragHandler>(before));
                Assert.AreSame(scroll.gameObject,ExecuteEvents.GetEventHandler<IDragHandler>(before));
                Assert.IsTrue(Enumerable.Range(0,scroll.onValueChanged.GetPersistentEventCount()).Any(k=>
                    scroll.onValueChanged.GetPersistentTarget(k)==vv&&scroll.onValueChanged.GetPersistentMethodName(k)=="_AuiVirtualScrollChanged"));

                ExecuteEvents.Execute(before,pointer,ExecuteEvents.pointerEnterHandler);
                float initial = scroll.content.anchoredPosition.y;
                pointer.scrollDelta = new Vector2(0,-8);
                Assert.AreSame(scroll.gameObject,ExecuteEvents.ExecuteHierarchy(before,pointer,ExecuteEvents.scrollHandler));
                yield return null;
                yield return null;
                Assert.Greater(scroll.content.anchoredPosition.y,initial);
                Assert.Greater(vv.RepeatDataIndex(vr,0),0,"Scrolling must rebind the visible data window.");
                Assert.AreSame(before,vv.elemObjects[vv.RowElem(vr,0,0)]);

                Assert.IsTrue(vv.ScrollVirtualRepeatTo(vr,10002));
                Assert.AreEqual(10002,vv.RepeatDataIndex(vr,9));
                Assert.AreSame(before,vv.elemObjects[vv.RowElem(vr,0,0)]);
                var last = vv.elemObjects[vv.RowElem(vr,9,0)];
                ExecuteEvents.Execute(last,pointer,ExecuteEvents.pointerClickHandler);
                Assert.IsTrue(vv.elemText.Any(t=>t!=null&&t.text=="Selected track 10003"));
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
                UnityEngine.Object.Destroy(virtualRoot);
                if(eventRoot!=null) UnityEngine.Object.Destroy(eventRoot);
            }
            yield return new ExitPlayMode();
        }
    }
}
