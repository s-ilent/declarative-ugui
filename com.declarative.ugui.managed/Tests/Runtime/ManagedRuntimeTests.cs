// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Armagan.AUI.Managed.Tests
{
    public class ManagedRuntimeTests
    {
        private static AuiView CreateView(System.Action<AuiView> prepare=null)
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
            prepare?.Invoke(view);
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
        public IEnumerator ProceduralStateCascadeUsesLastMatchingDeclarationAndRestoresBaseline()
        {
            var view=CreateView(v=>
            {
                v.elemProcedural=new[]{false,true};
                v.elemTag=new[]{-1,0};v.elemNode=new[]{0,1};
                v.elemSubtreeEnd=new[]{2,2};v.elemClass0=new int[2];v.elemClass1=new int[2];
                v.inheritedProps=new int[0];
                // Normal, two selected declarations, disabled, and a legacy hover border.
                v.ruleTag=new[]{0,0,0,0,0};v.ruleClass=new[]{-1,-1,-1,-1,-1};v.ruleNode=new[]{-1,-1,-1,-1,-1};
                v.ruleState=new[]{AuiView.STATE_NORMAL,AuiView.STATE_SELECTED,AuiView.STATE_SELECTED,AuiView.STATE_DISABLED,AuiView.STATE_HOVER};
                v.ruleDeclStart=new[]{0,1,2,3,4};v.ruleDeclCount=new[]{1,1,1,1,1};
                v.declProp=new[]{AuiView.PROP_BG,AuiView.PROP_BG,AuiView.PROP_BG,AuiView.PROP_BG,AuiView.PROP_BORDER};
                v.declRef=new[]{-1,-1,-1,-1,-1};
                v.declValue=new[]{(Vector4)Color.red,(Vector4)Color.green,(Vector4)Color.blue,(Vector4)Color.gray,(Vector4)Color.white};
                v.bucketStart=new[]{0};v.bucketCount=new[]{5};v.bucketRules=new[]{0,1,2,3,4};
            });
            try
            {
                var image=view.elemBg[1];
                Assert.AreEqual(Color.red,image.color);
                view.SetToggle(1,true);
                Assert.AreEqual(Color.blue,image.color,"Last matching state declaration wins.");
                view.SetEnabledElem(1,false);
                Assert.AreEqual(Color.gray,image.color);
                view.SetEnabledElem(1,true);
                Assert.AreEqual(Color.blue,image.color,"Disabled must not forget selection.");
                view.SetToggle(1,false);
                Assert.AreEqual(Color.red,image.color,"No state leaves the normal tint.");
                yield return null;
            }
            finally { Object.Destroy(view.gameObject); }
        }

        [UnityTest]
        public IEnumerator StableBoundStyleWritesAvoidCascadeButRestoreDirectOverride()
        {
            var view=CreateView(v=>
            {
                v.elemTag=new[]{-1,0};v.elemNode=new[]{0,1};
                v.elemSubtreeEnd=new[]{2,2};v.elemClass0=new int[2];v.elemClass1=new int[2];
                v.inheritedProps=new int[0];
                v.ruleTag=new[]{0};v.ruleClass=new[]{-1};v.ruleNode=new[]{-1};
                v.ruleState=new[]{AuiView.STATE_NORMAL};
                v.ruleDeclStart=new[]{0};v.ruleDeclCount=new[]{1};
                v.declProp=new[]{AuiView.PROP_BG};v.declRef=new[]{-1};
                v.declValue=new[]{(Vector4)Color.red};
                v.bucketStart=new[]{0};v.bucketCount=new[]{1};v.bucketRules=new[]{0};
                v.elemGroups[1]=v.elemObjects[1].AddComponent<CanvasGroup>();
                v.tagNames=new[]{"button"};v.classNames=new[]{"test"};
                v.starNames=new[]{"*p-4"};v.elemClass0[1]=1;
                v.idNames=new[]{"button","testId"};v.idElem=new[]{0,1};
            });
            try
            {
                view.SetReducedMotion(true);
                var image=view.elemBg[1];
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                Assert.AreEqual(Color.blue,image.color);
                // A direct write to a different property survives an identical
                // binding repaint; an actual cascade change may replace it.
                view.SetOpacity(1,.7f);
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                var group=view.elemGroups[1];
                Assert.AreEqual(.7f,group.alpha,.001f);
                // A direct write to the bound property invalidates the no-op.
                view.SetBackgroundColor(1,Color.green);
                Assert.AreEqual(Color.green,image.color);
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                Assert.AreEqual(Color.blue,image.color);
                var close=new Color(0,0,1f,.999999f);
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,close);
                Assert.AreEqual(close.a,image.color.a,1e-7f);
                Assert.AreEqual(1,view.GetElement("button"));
                Assert.AreEqual(0,view.GetElement("#button"));
                Assert.AreEqual(1,view.GetElement("testId"));
                Assert.AreEqual(1,view.GetElement(".test"));
                Assert.AreEqual(view.GetElements(".test")[0],view.GetElement(".test"));
                view.RemoveClassNamed(1,"test");
                Assert.AreEqual(-1,view.GetElement(".test"));
                view.AddClassNamed(1,"test");
                Assert.AreEqual(1,view.GetElement(".test"));
                Assert.AreEqual(-1,view.GetElement(".*p-4"));
                Assert.AreEqual(-1,view.GetElement("unknown"));
                yield return null;
            }
            finally{Object.Destroy(view.gameObject);}
        }

        [UnityTest]
        public IEnumerator DelayedDispatchKeepsOrderWhenCallbacksCancelAndEnqueue()
        {
            var a=new GameObject("Scheduler A").AddComponent<AuiSignal>();
            var b=new GameObject("Scheduler B").AddComponent<AuiSignal>();
            var c=new GameObject("Scheduler C").AddComponent<AuiSignal>();
            var calls=new List<string>();
            int firstFrame=-1,nextFrame=-1;
            try
            {
                b.gameObject.SetActive(false);
                // The older, not-yet-due entry must not block due events.
                AuiManagedScheduler.Frames(a,()=>calls.Add("future"),30);
                AuiManagedScheduler.Frames(a,()=>
                {
                    firstFrame=Time.frameCount;
                    calls.Add("first");
                    AuiManagedScheduler.Cancel(b);
                    AuiManagedScheduler.Frames(b,()=>{nextFrame=Time.frameCount;calls.Add("next");},1);
                },1);
                AuiManagedScheduler.Frames(b,()=>calls.Add("cancelled"),1);
                AuiManagedScheduler.Frames(c,()=>calls.Add("second"),1);
                AuiManagedScheduler.Frames(a,()=>calls.Add("third"),1);
                for(int i=0;i<10&&nextFrame<0;i++)yield return null;
                CollectionAssert.AreEqual(new[]{"first","second","third","next"},calls);
                Assert.Greater(nextFrame,firstFrame,"Enqueued work must not run in the dispatching frame.");
                AuiManagedScheduler.Cancel(a);
                AuiManagedScheduler.Seconds(c,()=>calls.Add("seconds"),0);
                for(int i=0;i<10&&calls.Count<5;i++)yield return null;
                CollectionAssert.AreEqual(new[]{"first","second","third","next","seconds"},calls);
            }
            finally
            {
                AuiManagedScheduler.Cancel(a);AuiManagedScheduler.Cancel(b);AuiManagedScheduler.Cancel(c);
                Object.Destroy(a.gameObject);Object.Destroy(b.gameObject);Object.Destroy(c.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator DelayedBurstDoesNotDropOrDuplicateCallbacks()
        {
            var owner=new GameObject("Scheduler burst").AddComponent<AuiSignal>();
            var calls=new List<int>(256);
            try
            {
                for(int i=0;i<256;i++)
                {
                    int index=i;
                    AuiManagedScheduler.Frames(owner,()=>calls.Add(index),1);
                }
                for(int i=0;i<10&&calls.Count<256;i++)yield return null;
                Assert.AreEqual(256,calls.Count);
                for(int i=0;i<256;i++)Assert.AreEqual(i,calls[i]);
                yield return null;yield return null;
                Assert.AreEqual(256,calls.Count);
            }
            finally{AuiManagedScheduler.Cancel(owner);Object.Destroy(owner.gameObject);}
        }

        // A deliberately isolated workload: no UI/animation, only scheduler
        // dispatch. Reuse callbacks so the measurement isn't dominated by
        // delegate creation in the benchmark itself.
        [UnityTest, Explicit("Record CPU Timeline and GC.Alloc in Unity Profiler.")]
        public IEnumerator SchedulerScalingTrace()
        {
            foreach(int count in new[]{1,10,50,200})
            {
                var owners=new AuiSignal[count];
                int calls=0;
                System.Action callback=()=>calls++;
                var enqueueMarker=new ProfilerMarker("DuGUI.Trace.Scheduler.Enqueue."+count);
                try
                {
                    for(int i=0;i<count;i++)owners[i]=new GameObject("Scheduler probe").AddComponent<AuiSignal>();
                    for(int frame=0;frame<150;frame++)
                    {
                        using(enqueueMarker.Auto())
                            for(int i=0;i<count;i++)AuiManagedScheduler.Frames(owners[i],callback,1);
                        yield return null;
                    }
                    for(int i=0;i<10&&calls<count*150;i++)yield return null;
                    Assert.AreEqual(count*150,calls);
                }
                finally
                {
                    foreach(var owner in owners)
                        if(owner!=null){AuiManagedScheduler.Cancel(owner);Object.Destroy(owner.gameObject);}
                }
                yield return null;
            }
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
