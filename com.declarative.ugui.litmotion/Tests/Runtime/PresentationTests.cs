// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeclarativeUGUI.LitMotionBackend.Tests
{
    public sealed class PresentationTests
    {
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
