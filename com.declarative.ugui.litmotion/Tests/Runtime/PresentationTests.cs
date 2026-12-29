// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DeclarativeUGUI.LitMotionBackend.Tests
{
    public sealed class PresentationTests
    {
        [UnityTest] public IEnumerator OverlayGatesInputAndRestoresAuthoredFlags()
        {
            var root=new GameObject("Overlay");root.SetActive(false);
            var driver=root.AddComponent<AuiLitModal>();
            CanvasGroup Part(string name)
            {
                var group=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                group.transform.SetParent(root.transform,false);return group;
            }
            driver.dialog=Part("Dialog");driver.backdrop=Part("Shield");
            var body=Part("Body");var disabled=Part("Disabled");
            driver.underlying=new[]{body,disabled};
            driver.underlyingInteractable=new[]{true,false};
            driver.underlyingRaycasts=new[]{true,false};
            driver.duration=.2f;
            try
            {
                root.SetActive(true);
                Assert.IsFalse(driver.dialog.gameObject.activeSelf);
                Assert.IsFalse(disabled.interactable);Assert.IsFalse(disabled.blocksRaycasts);
                driver.Open();driver.Close(); // Ignore conflicting requests during a fade.
                Assert.IsTrue(driver.dialog.gameObject.activeSelf);
                Assert.IsFalse(driver.dialog.interactable);Assert.IsTrue(driver.backdrop.blocksRaycasts);
                Assert.IsFalse(body.interactable);Assert.IsFalse(body.blocksRaycasts);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual(1,driver.dialog.alpha,.001f);Assert.IsTrue(driver.dialog.interactable);
                driver.Close();
                Assert.IsTrue(driver.backdrop.blocksRaycasts);Assert.IsFalse(body.interactable);
                root.SetActive(false);yield return new WaitForSeconds(.3f);root.SetActive(true);
                Assert.IsFalse(driver.dialog.gameObject.activeSelf);Assert.IsFalse(driver.backdrop.gameObject.activeSelf);
                Assert.IsTrue(body.interactable);Assert.IsTrue(body.blocksRaycasts);
                Assert.IsFalse(disabled.interactable);Assert.IsFalse(disabled.blocksRaycasts);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator CrossfadePages(){yield return ExercisePages(false);}
        [UnityTest] public IEnumerator SequentialPages(){yield return ExercisePages(true);}
        private IEnumerator ExercisePages(bool sequential)
        {
            var root=new GameObject("Page group");root.SetActive(false);
            var driver=root.AddComponent<AuiLitPages>();
            driver.strip=new GameObject("Tabs",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            driver.strip.transform.SetParent(root.transform,false);
            driver.pages=new CanvasGroup[3];driver.tabs=new Button[3];
            for(int i=0;i<3;i++)
            {
                driver.pages[i]=new GameObject("Page "+i,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                driver.pages[i].transform.SetParent(root.transform,false);
                driver.tabs[i]=new GameObject("Tab "+i,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                driver.tabs[i].transform.SetParent(driver.strip.transform,false);
                int index=i;driver.tabs[i].onClick.AddListener(()=>driver.Request(index));
            }
            driver.defaultIndex=1;driver.duration=.4f;driver.sequential=sequential;
            var retained= new GameObject("Retained toggle",typeof(RectTransform),typeof(Toggle)).GetComponent<Toggle>();
            retained.transform.SetParent(driver.pages[1].transform,false);retained.isOn=false;
            try
            {
                root.SetActive(true);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);
                Assert.IsFalse(driver.pages[0].gameObject.activeSelf);
                driver.Request(-1);driver.Request(3);driver.Request(1);
                Assert.IsTrue(driver.strip.blocksRaycasts);
                driver.tabs[0].onClick.Invoke();
                Assert.IsFalse(driver.strip.blocksRaycasts);Assert.IsFalse(driver.pages[1].interactable);
                Assert.IsTrue(driver.pages[0].gameObject.activeSelf);
                driver.Request(2); // ignore requests while gated
                yield return new WaitForSeconds(.1f);
                Assert.IsTrue(driver.pages[1].alpha<1);
                if(sequential)Assert.AreEqual(0,driver.pages[0].alpha,.001f);
                else Assert.Greater(driver.pages[0].alpha,0);
                yield return new WaitForSeconds(.45f);
                Assert.IsTrue(driver.pages[0].gameObject.activeSelf);
                Assert.IsFalse(driver.pages[1].gameObject.activeSelf);Assert.IsFalse(driver.pages[2].gameObject.activeSelf);
                Assert.IsTrue(driver.strip.blocksRaycasts);Assert.IsFalse(driver.tabs[0].interactable);
                driver.Request(1);root.SetActive(false);
                yield return new WaitForSeconds(.5f);
                root.SetActive(true);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);Assert.AreEqual(1,driver.pages[1].alpha);
                Assert.IsFalse(driver.pages[0].gameObject.activeSelf);Assert.IsFalse(retained.isOn);
                Assert.IsTrue(driver.strip.blocksRaycasts);Assert.IsFalse(driver.tabs[1].interactable);
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator DelayExitReverseAndDisable()
        {
            var root=new GameObject("Presentation");root.SetActive(false);
            var child=new GameObject("Child");child.transform.SetParent(root.transform,false);
            var gate=root.AddComponent<CanvasGroup>();var group=child.AddComponent<CanvasGroup>();
            var driver=root.AddComponent<AuiLitPresentation>();
            driver.gate=gate;driver.gateAlpha=1;driver.targets=new[]{group};driver.alpha=new[]{.8f};driver.scale=new[]{Vector3.one};
            driver.enterDuration=new[]{.2f};driver.exitDuration=new[]{.2f};driver.enterDelay=new[]{.1f};driver.exitDelay=new[]{0f};
            driver.enterScale=new[]{true};driver.exitScale=new[]{true};driver.enterEase=new[]{2};driver.exitEase=new[]{1};driver.enterTime=.3f;driver.exitTime=.2f;
            try
            {
                root.SetActive(true);Assert.AreEqual(0,group.alpha,.001f);Assert.IsFalse(gate.blocksRaycasts);
                yield return new WaitForSeconds(.4f);Assert.AreEqual(.8f,group.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
                driver.Exit();Assert.IsFalse(gate.blocksRaycasts);yield return new WaitForSeconds(.06f);driver.Enter();
                yield return new WaitForSeconds(.4f);Assert.AreEqual(.8f,group.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
                driver.Exit();yield return new WaitForSeconds(.3f);Assert.AreEqual(0,gate.alpha,.001f);Assert.IsFalse(gate.blocksRaycasts);
                driver.Enter();root.SetActive(false);yield return new WaitForSeconds(.4f);Assert.IsFalse(gate.blocksRaycasts);
                root.SetActive(true);yield return new WaitForSeconds(.4f);Assert.AreEqual(1,gate.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
                Assert.IsNull(root.GetComponent<Animator>());
            }
            finally{Object.Destroy(root);}
        }
    }
}
