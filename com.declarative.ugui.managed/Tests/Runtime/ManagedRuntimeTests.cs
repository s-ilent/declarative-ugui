// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Armagan.AUI.Managed.Tests
{
    public class ManagedRuntimeTests
    {
        private static AuiView CreateView()
        {
            var root = new GameObject("Managed view", typeof(RectTransform), typeof(Canvas));
            var content = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
            content.transform.SetParent(root.transform, false);
            var toggle = new GameObject("Toggle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(AuiSignal));
            toggle.transform.SetParent(content.transform, false);
            var view = root.AddComponent<AuiView>();
            view.layoutEnabled = false;
            view.content = content;
            view.contentRect = (RectTransform)content.transform;
            view.contentGroup = content.GetComponent<CanvasGroup>();
            view.elemObjects = new[] { content, toggle };
            view.elemRects = new[] { view.contentRect, (RectTransform)toggle.transform };
            view.elemGroups = new[] { view.contentGroup, (CanvasGroup)null };
            view.elemBg = new[] { (Image)null, toggle.GetComponent<Image>() };
            view.elemBorder = new Image[2]; view.elemIcon = new Image[2];
            view.elemText = new TextMeshProUGUI[2]; view.elemSliders = new Slider[2];
            view.elemButtons = new[] { (Button)null, toggle.GetComponent<Button>() };
            view.elemBasePos = new Vector2[2]; view.elemSignal = new[] { -1, 0 };
            view.elemKey = new[] { -1, -1 }; view.elemKind = new[] { AuiView.KIND_NONE, AuiView.KIND_TOGGLE };
            view.sigElem = new[] { 1 };
            var signal = toggle.GetComponent<AuiSignal>(); signal.view = view; signal.id = 0;
            view.signals = new[] { signal };
            toggle.GetComponent<Button>().onClick.AddListener(signal._Click);
            view.showKind = AuiView.TRANS_FADE_SCALE; view.showDur = .06f; view.hideDur = .06f;
            view.EnsureStarted();
            return view;
        }

        [UnityTest]
        public IEnumerator ToggleAndVisibilityUseOriginalRuntime()
        {
            var view = CreateView();
            try
            {
                Assert.IsTrue(view.IsVisible());
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));
                view.SetEnabledElem(1, false);
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));
                view.Hide();
                Assert.IsFalse(view.contentGroup.blocksRaycasts);
                yield return new WaitForSeconds(.2f);
                Assert.IsFalse(view.content.activeSelf);
                view.Show();
                Assert.IsTrue(view.content.activeSelf);
                yield return new WaitForSeconds(.2f);
                Assert.AreEqual(1f, view.contentGroup.alpha, .01f);
                Assert.AreEqual(Vector3.one, view.contentRect.localScale);
                Assert.IsTrue(view.contentGroup.blocksRaycasts);
            }
            finally { Object.Destroy(view.gameObject); }
        }

        [UnityTest]
        public IEnumerator ProceduralMarkTracksSelectionEvenWithoutStateRules()
        {
            var view=CreateView();
            try
            {
                var mark=new GameObject("Mark",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                mark.transform.SetParent(view.elemObjects[1].transform,false);
                mark.enabled=false;
                view.elemSelectionMark=new Image[]{null,mark};
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));Assert.IsTrue(mark.enabled);
                view.SetEnabledElem(1,false);
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));Assert.IsTrue(mark.enabled);
                view.SetToggle(1,false);
                Assert.IsFalse(mark.enabled);
                view.SetToggle(1,true);
                Assert.IsTrue(mark.enabled);
                view.SetEnabledElem(1,true);
                view.elemButtons[1].onClick.Invoke();
                Assert.IsFalse(view.GetToggle(1));Assert.IsFalse(mark.enabled);
                yield return null;
            }
            finally { Object.Destroy(view.gameObject); }
        }

        [UnityTest]
        public IEnumerator DelayedEventCanReachInactiveChild()
        {
            var view = CreateView();
            int calls = 0;
            try
            {
                view.gameObject.SetActive(false);
                AuiManagedScheduler.Frames(view, () => calls++, 1);
                Assert.AreEqual(0, calls);
                for (int i = 0; i < 5 && calls == 0; i++) yield return null;
                Assert.AreEqual(1, calls);
                AuiManagedScheduler.Frames(view, () => calls++, 1);
                AuiManagedScheduler.Cancel(view);
                yield return null; yield return null;
                Assert.AreEqual(1, calls);
            }
            finally { Object.Destroy(view.gameObject); }
        }
    }
}
