// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using Armagan.AUI.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.AssetImporters;
using UnityEditor.Events;

namespace DeclarativeUGUI.Editor
{
    // Editor-only contract shared by the optional presentation adapters.
    public sealed class PageGroupPlan
    {
        public GameObject Root;
        public CanvasGroup[] Pages;
        public CanvasGroup[] AncestorPages;
        public CanvasGroup Strip;
        public Button[] Tabs;
        public Button[] Links;
        public int[] LinkDestinations;
        public int HistoryCapacity;
        public Button[] BackButtons, ForwardButtons;
        public Selectable[] InitialFocus;
        public LifecyclePlan[] Contents;
        public TMPro.TMP_Dropdown Selector;
        public int DefaultIndex;
        public float Duration;
        public bool Sequential;
        public float[] EnterDuration, ExitDuration, ScaleFactor;
        public Vector2[] SlideOffset;
        public int[] ScaleOrigin;
        public int[] EnterEffect, ExitEffect, EnterEase, ExitEase;
    }

    /// <summary>
    /// Page navigation shares the selected presentation backend. The native fallback
    /// uses bounded Animator state machines; tween adapters use event-driven fades.
    /// Explicit source/destination clips make interaction gating and sequential
    /// fades deterministic rather than relying on blending boolean curves.
    /// </summary>
    internal static class PageGroupBaker
    {
        internal static void Bake(AssetImportContext ctx,AuiCompileResult r,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            // Parent drivers must exist before nested adapters bind their ancestry.
            foreach(var group in r.Info.PageGroups.OrderBy(g=>NativePageGroups.AncestorPages(g.Node).Count())) BakeGroup(ctx,r,group,NativePageGroups.Selector(r,group),objects,backend);
        }

        static CanvasGroup Gate(GameObject go)
        {
            var group=go.GetComponent<CanvasGroup>();
            return group!=null?group:go.AddComponent<CanvasGroup>();
        }

        static AnimationCurve Step(float start,float finish,float time)
        {
            var curve=new AnimationCurve(new Keyframe(0,start),new Keyframe(time,finish));
            for(int i=0;i<curve.length;i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Constant);
            }
            return curve;
        }
        static void Bind(AnimationClip clip,string path,Type type,string property,AnimationCurve curve)
            =>AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,type,property),curve);

        static void BakeGroup(AssetImportContext ctx,AuiCompileResult r,AuiPageGroup group,AuiNode selectorNode,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            var root=objects[group.Node.Parent.Index];
            if(root.GetComponent<Animator>()!=null)
                throw new InvalidOperationException("A page-group host already has an Animator: "+group.Id);
            var pages=group.Pages.Select(n=>Gate(objects[n.Index])).ToArray();
            var ancestorPages=NativePageGroups.AncestorPages(group.Node).Select(n=>Gate(objects[n.Index])).ToArray();
            var selector=selectorNode==null?null:objects[selectorNode.Index].GetComponent<TMPro.TMP_Dropdown>();
            if(selector!=null&&backend==PresentationBackend.Animator)
                throw new InvalidOperationException("page-select requires LitMotion or VRCTween; Animator supports tabs.");
            var menu=NativePageGroups.Menu(r,group);
            var strip=Gate(objects[(selectorNode??menu??group.Tabs).Index]);
            var primary=menu==null?group.TabNodes.ToArray():NativePageGroups.Links(r,group).Where(n=>NativePageGroups.IsPrimaryLink(r,n)).ToArray();
            // Map by authored page ID, not visual order. Arbitrary menu layouts reuse
            // the same primary-selection table and gate as conventional tabs.
            var tabs=selector!=null?Array.Empty<Button>():group.Pages.Select(page=>
                objects[primary.Single(t=>t.Get(menu==null?"page":"page-link")==page.Id).Index].GetComponent<Button>()).ToArray();
            var secondary=NativePageGroups.Links(r,group).Where(n=>!NativePageGroups.IsPrimaryLink(r,n)).ToArray();
            var links=secondary.Select(n=>objects[n.Index].GetComponent<Button>()).ToArray();
            var linkDestinations=secondary.Select(n=>group.IndexOfPage(n.Get("page-link"))).ToArray();
            if(backend!=PresentationBackend.LitMotion&&group.Pages.Any(n=>n.HasAttribute("initial-focus")))
                throw new InvalidOperationException("initial-focus on a page requires LitMotion; other backends do not force selection.");
            var initialFocus=group.Pages.Select(n=>
            {
                var target=NativeModal.InitialFocus(r,n);
                if(target==null)return null;
                var control=objects[target.Index].GetComponent<Selectable>();
                if(control==null)throw new InvalidOperationException("initial-focus control was not built: "+target.Id);
                return control;
            }).ToArray();
            var contents=group.Pages.Select(n=>LifecycleBaker.BuildPlan(r,objects,n)).ToArray();
            var historyCapacity=NativePageGroups.HistoryCapacity(group);
            if(historyCapacity>0&&backend==PresentationBackend.Animator)
                throw new InvalidOperationException("page-history requires LitMotion or VRCTween. Animator supports explicit page-link destinations.");
            var backButtons=NativePageGroups.HistoryButtons(r,group,false).Select(n=>objects[n.Index].GetComponent<Button>()).ToArray();
            var forwardButtons=NativePageGroups.HistoryButtons(r,group,true).Select(n=>objects[n.Index].GetComponent<Button>()).ToArray();
            foreach(var button in backButtons.Concat(forwardButtons))button.interactable=false;
            var selected=group.DefaultIndex;
            float duration=NativePageGroups.Duration(group);
            bool sequential=group.Mode=="sequential";
            var enterDuration=new float[pages.Length];var exitDuration=new float[pages.Length];
            var scaleFactor=new float[pages.Length];var slideOffset=new Vector2[pages.Length];
            var scaleOrigin=new int[pages.Length];
            var enterEffect=new int[pages.Length];var exitEffect=new int[pages.Length];
            var enterEase=new int[pages.Length];var exitEase=new int[pages.Length];
            for(int i=0;i<pages.Length;i++)
            {
                var style=r.Styles[group.Pages[i].Index];
                scaleFactor[i]=NativeLifecycle.ScaleFactor(style);
                scaleOrigin[i]=NativeLifecycle.Origin(style);
                slideOffset[i]=new Vector2(NativeLifecycle.SlideX(style),NativeLifecycle.SlideY(style));
                NativePageGroups.Motion(group,style,true,out enterDuration[i],out enterEffect[i],out enterEase[i]);
                NativePageGroups.Motion(group,style,false,out exitDuration[i],out exitEffect[i],out exitEase[i]);
            }
            // Same serialized preview and initial input state for every backend.
            for(int i=0;i<pages.Length;i++)
            {
                bool show=i==selected;
                pages[i].alpha=show?1:0;
                pages[i].interactable=show;pages[i].blocksRaycasts=show;
                pages[i].gameObject.SetActive(show);
                if(selector==null)tabs[i].interactable=!show;
            }
            strip.interactable=true;strip.blocksRaycasts=true;
            if(selector!=null)selector.SetValueWithoutNotify(selected);

            if(backend!=PresentationBackend.Animator)
            {
                var adapter=ViewLifecycleBackend.Find(backend);
                if(adapter==null)throw new InvalidOperationException("Install the optional "+backend+" presentation backend package.");
                adapter.BakePages(ctx,new PageGroupPlan
                {
                    Root=root,Pages=pages,AncestorPages=ancestorPages,Strip=strip,Tabs=tabs,Links=links,LinkDestinations=linkDestinations,Selector=selector,DefaultIndex=selected,InitialFocus=initialFocus,
                    Duration=duration,Sequential=sequential,Contents=contents.Any(x=>x!=null)?contents:null,
                    HistoryCapacity=historyCapacity,BackButtons=backButtons,ForwardButtons=forwardButtons,
                    EnterDuration=enterDuration,ExitDuration=exitDuration,EnterEffect=enterEffect,ExitEffect=exitEffect,EnterEase=enterEase,ExitEase=exitEase,
                    ScaleFactor=scaleFactor,SlideOffset=slideOffset,ScaleOrigin=scaleOrigin
                });
                return;
            }
            string prefix="pages-"+group.Id+"-";
            string PathOf(Component c)=>AnimationUtility.CalculateTransformPath(c.transform,root.transform);
            string Trigger(int i)=>"Page_"+group.Pages[i].Id;
            T Add<T>(string name,T obj) where T:UnityEngine.Object
            {
                obj.name=prefix+name;
                ctx.AddObjectToAsset(obj.name,obj);
                return obj;
            }

            AnimationClip MakeClip(int from,int to)
            {
                bool moving=from!=to;
                float childExit=contents[from]?.ExitTime??0,childEnter=contents[to]?.EnterTime??0;
                float outgoingTime=childExit+exitDuration[from];
                float delay=sequential?outgoingTime:0;
                float end=moving?Mathf.Max(1f/60,Mathf.Max(outgoingTime,delay+Mathf.Max(enterDuration[to],childEnter))):1f/60;
                var clip=new AnimationClip{frameRate=60};
                for(int i=0;i<pages.Length;i++)
                {
                    bool initial=i==from, final=i==to;
                    // Inactive pages do not keep drawing, running layout or receiving input.
                    string path=PathOf(pages[i]);
                    Bind(clip,path,typeof(GameObject),"m_IsActive",Step(initial||final?1:0,final?1:0,end));
                    var alpha=moving&&initial
                        ?LifecycleBaker.Curve(1,0,childExit,exitDuration[i],exitEase[i],end)
                        :moving&&final
                            ?LifecycleBaker.Curve(0,1,delay,enterDuration[i],enterEase[i],end)
                            :Step(final?1:0,final?1:0,end);
                    Bind(clip,path,typeof(CanvasGroup),"m_Alpha",alpha);
                    var rect=(RectTransform)pages[i].transform;
                    int effect=moving?(initial?exitEffect[i]:final?enterEffect[i]:0):0;
                    float effectDelay=moving?(final?delay:initial?childExit:0):0;
                    float effectDuration=moving&&initial?exitDuration[i]:moving&&final?enterDuration[i]:end;
                    int easing=initial?exitEase[i]:enterEase[i];
                    if(((enterEffect[i]|exitEffect[i])&1)!=0)
                    {
                        var scale=rect.localScale;
                        foreach(var axis in new[]{"x","y","z"})
                        {
                            float v=axis=="x"?scale.x:axis=="y"?scale.y:scale.z;
                            float a=moving&&final&&(effect&1)!=0?v*scaleFactor[i]:v;
                            float b=moving&&initial&&(effect&1)!=0?v*scaleFactor[i]:v;
                            Bind(clip,path,typeof(Transform),"m_LocalScale."+axis,LifecycleBaker.Curve(a,b,effectDelay,effectDuration,easing,end));
                        }
                    }
                    if(((enterEffect[i]|exitEffect[i])&2)!=0 || (scaleOrigin[i]>=0&&((enterEffect[i]|exitEffect[i])&1)!=0))
                    {
                        var hidden=(effect&2)!=0?slideOffset[i]:Vector2.zero;
                        if((effect&1)!=0)hidden+=LifecycleBaker.OriginOffset(rect,scaleOrigin[i],scaleFactor[i]);
                        foreach(var axis in new[]{"x","y"})
                        {
                            float v=axis=="x"?rect.anchoredPosition.x:rect.anchoredPosition.y;
                            float offset=axis=="x"?hidden.x:hidden.y;
                            float a=moving&&final?v+offset:v;
                            float b=moving&&initial?v+offset:v;
                            Bind(clip,path,typeof(RectTransform),"m_AnchoredPosition."+axis,LifecycleBaker.Curve(a,b,effectDelay,effectDuration,easing,end));
                        }
                    }
                    foreach(var field in new[]{"m_Interactable","m_BlocksRaycasts"})
                        Bind(clip,path,typeof(CanvasGroup),field,Step(!moving&&final?1:0,final?1:0,end));

                    LifecycleBaker.BindScoped(clip,root,contents[i],moving&&(initial||final),final,final?delay:0,end);

                    // The selected tab uses its existing disabled skin. All other tabs
                    // are enabled only once the transition has finished.
                    Bind(clip,PathOf(tabs[i]),typeof(Button),"m_Interactable",Step(!moving&&!final?1:0,final?0:1,end));
                }
                foreach(var field in new[]{"m_Interactable","m_BlocksRaycasts"})
                    Bind(clip,PathOf(strip),typeof(CanvasGroup),field,Step(moving?0:1,1,end));
                return clip;
            }

            var controller=Add("controller",new AnimatorController());
            var machine=Add("machine",new AnimatorStateMachine());
            var stable=new AnimatorState[pages.Length];
            var states=new List<ChildAnimatorState>();
            AnimatorState State(string key,AnimationClip clip,Vector3 position)
            {
                var motion=Add("clip-"+key,clip);
                var state=Add("state-"+key,new AnimatorState{motion=motion,writeDefaultValues=false});
                states.Add(new ChildAnimatorState{state=state,position=position});
                return state;
            }
            for(int i=0;i<pages.Length;i++)
                stable[i]=State("show-"+group.Pages[i].Id,MakeClip(i,i),new Vector3(250,70+i*80,0));
            machine.defaultState=stable[selected];
            // A navigation request is accepted from a stable page. The tabs are
            // disabled during the pair clip; completion has no script callback.
            for(int i=0;i<pages.Length;i++)
            {
                var transitions=new List<AnimatorStateTransition>();
                for(int j=0;j<pages.Length;j++)
                {
                    if(i==j)continue;
                    string key=group.Pages[i].Id+"~"+group.Pages[j].Id;
                    var pair=State(key,MakeClip(i,j),new Vector3(540+200*i,70+j*65,0));
                    var start=Add("request-"+key,new AnimatorStateTransition
                    {
                        destinationState=pair,hasExitTime=false,hasFixedDuration=true,duration=0,canTransitionToSelf=false
                    });
                    start.AddCondition(AnimatorConditionMode.If,0,Trigger(j));
                    transitions.Add(start);
                    var finish=Add("finish-"+key,new AnimatorStateTransition
                    {
                        destinationState=stable[j],hasExitTime=true,exitTime=1,hasFixedDuration=true,duration=0
                    });
                    pair.transitions=new[]{finish};
                }
                // Consume a redundant request rather than leave a stale trigger.
                var same=Add("stay-"+group.Pages[i].Id,new AnimatorStateTransition
                {
                    destinationState=stable[i],hasExitTime=false,hasFixedDuration=true,duration=0,canTransitionToSelf=true
                });
                same.AddCondition(AnimatorConditionMode.If,0,Trigger(i));
                transitions.Add(same);
                stable[i].transitions=transitions.ToArray();
            }
            machine.states=states.ToArray();
            controller.parameters=Enumerable.Range(0,pages.Length).Select(i=>new AnimatorControllerParameter
            {
                name=Trigger(i),type=AnimatorControllerParameterType.Trigger
            }).ToArray();
            controller.layers=new[]{new AnimatorControllerLayer{name="Pages",stateMachine=machine,defaultWeight=1}};
            var animator=root.AddComponent<Animator>();
            animator.runtimeAnimatorController=controller;
            animator.applyRootMotion=false;
            animator.updateMode=AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            // Retain a nested group's current selection when its enclosing page is hidden.
            animator.keepAnimatorStateOnDisable=ancestorPages.Length>0;

            for(int i=0;i<tabs.Length;i++)
                UnityEventTools.AddStringPersistentListener(tabs[i].onClick,animator.SetTrigger,Trigger(i));
            for(int i=0;i<links.Length;i++)
                UnityEventTools.AddStringPersistentListener(links[i].onClick,animator.SetTrigger,Trigger(linkDestinations[i]));
        }
    }
}
