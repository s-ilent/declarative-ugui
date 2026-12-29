// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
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
        public IEnumerator MixerTextInputUsesPreparedAssetInPlayMode()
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
                view.elemButtons[input].onClick.Invoke();
                var field = root.GetComponentInChildren<TMP_InputField>(true);
                Assert.IsNotNull(field);
                Assert.AreEqual(16, field.characterLimit);
                Assert.AreEqual("Ready", field.text);
                Assert.AreSame(field.gameObject, EventSystem.current.currentSelectedGameObject);
                field.SetTextWithoutNotify("0123456789abcdefgh");
                field.onSubmit.Invoke(field.text);
                Assert.AreEqual("0123456789abcdef", view.GetText(status));
                yield return null;
                view.elemButtons[input].onClick.Invoke();
                field = root.GetComponentInChildren<TMP_InputField>(true);
                Assert.AreEqual("0123456789abcdef", field.text);
                field.SetTextWithoutNotify("Cancelled");
                view.inputPanel.Cancel();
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
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
                if (eventRoot != null) UnityEngine.Object.Destroy(eventRoot);
            }
            yield return new ExitPlayMode();
        }

        [Test]
        public void CataloguePagesAndVirtualWindowReuseImportedRows()
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var root=(GameObject)PrefabUtility.InstantiatePrefab(Load("ManagedLibraryDemo"),scene);
                var v=root.GetComponentInChildren<AuiView>(true);v.EnsureStarted();
                int r=v.RepeatIndexForElement(Element(v,"albums"));
                var row=v.elemObjects[v.RowElem(r,0,0)];
                Assert.AreEqual(168,v.GetRepeatPageCount(r));
                v.elemButtons[Element(v,"next")].onClick.Invoke();
                Assert.AreEqual(6,v.RepeatDataIndex(r,0));
                Assert.AreSame(row,v.elemObjects[v.RowElem(r,0,0)]);
                v.elemButtons[v.RowElem(r,0,0)].onClick.Invoke();
                StringAssert.Contains("10006",v.GetText(Element(v,"selection")));

                var virtualRoot=(GameObject)PrefabUtility.InstantiatePrefab(Load("ManagedVirtualListDemo"),scene);
                var vv=virtualRoot.GetComponentInChildren<AuiView>(true);vv.EnsureStarted();
                int vr=vv.RepeatIndexForElement(Element(vv,"tracks"));
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(vv.contentRect);
                var scroll=vv.repeatVirtualScroll[vr];
                var before=vv.elemObjects[vv.RowElem(vr,0,0)];
                Assert.IsTrue(Enumerable.Range(0,scroll.onValueChanged.GetPersistentEventCount()).Any(k=>
                    scroll.onValueChanged.GetPersistentTarget(k)==vv&&scroll.onValueChanged.GetPersistentMethodName(k)=="_AuiVirtualScrollChanged"));
                Assert.IsTrue(vv.ScrollVirtualRepeatTo(vr,10002));
                Assert.AreEqual(10002,vv.RepeatDataIndex(vr,9));
                Assert.AreSame(before,vv.elemObjects[vv.RowElem(vr,0,0)]);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
