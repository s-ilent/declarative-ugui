// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using Armagan.AUI.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.AssetImporters;
using UnityEditor.Events;

namespace DeclarativeUGUI.Editor
{
    public sealed class ModalPlan
    {
        public GameObject Root;
        public CanvasGroup Dialog, Backdrop;
        public CanvasGroup[] Underlying;
        public bool[] UnderlyingInteractable, UnderlyingRaycasts;
        public Button[] OpenButtons, CloseButtons;
        public TMPro.TMP_Text[] TextTargets, TextSources;
        public bool StartOpen, Dismissable;
        public Selectable InitialFocus;
        public LifecyclePlan Contents;
        public float Duration, EnterDuration, ExitDuration;
        public float ScaleFactor=.94f;
        public int ScaleOrigin=-1;
        public Vector2 SlideOffset=new Vector2(0,-16);
        public int EnterEffect, ExitEffect, EnterEase, ExitEase;
        public RectTransform PopupAnchor;
        public RectTransform[] PopupAnchors;
        public int PopupSide;
        public float PopupGap, Margin;
        public bool FitViewport, Flip;
        public int Alignment;
        public Vector2 PreferredSize;
        public bool Cascade;
        public CanvasGroup ParentDialog;
        public CanvasGroup[] PeerDialogs;
    }

    internal static class ModalBaker
    {
        internal static void Bake(AssetImportContext ctx,AuiCompileResult r,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            if(r.Info.Modals.Count==0)return;
            bool cascade=r.Info.Modals.Count>1;
            if(backend!=PresentationBackend.LitMotion&&r.Info.Modals.Any(m=>m.Node.HasAttribute("initial-focus")))
                throw new InvalidOperationException("initial-focus on a modal requires LitMotion; other backends do not force selection.");
            if(backend==PresentationBackend.Animator&&(cascade||r.Info.Modals.Any(m=>NativeModal.Anchored(m)||NativeModal.PlacementOptions(m)||m.Node.HasAttribute("modal-text-to"))))
                throw new InvalidOperationException("Cascading, responsive, trigger-relative or contextual text overlays require VRCTween or LitMotion. Animator supports a single explicitly placed overlay.");
            var root=objects[r.Doc.Root.Index];
            if(root.GetComponentsInChildren<CanvasGroup>(true).Any(g=>g.ignoreParentGroups))
                throw new InvalidOperationException("Modal presentation requires descendant CanvasGroups to respect their parents.");

            CanvasGroup Gate(GameObject go)
            {
                var group=go.GetComponent<CanvasGroup>();
                return group!=null?group:go.AddComponent<CanvasGroup>();
            }
            var dialogObjects=new HashSet<GameObject>(r.Info.Modals.Select(m=>objects[m.Node.Index]));
            var content=Enumerable.Range(0,root.transform.childCount).Select(i=>root.transform.GetChild(i).gameObject)
                .Where(go=>!dialogObjects.Contains(go)).Select(Gate).ToArray();
            var plans=new Dictionary<AuiModalInfo,ModalPlan>();
            foreach(var info in r.Info.Modals)
            {
                var dialog=objects[info.Node.Index];
                var image=dialog.GetComponent<Image>();
                if(image==null)throw new InvalidOperationException("Modal dialog requires an Image.");
                image.raycastTarget=true;
                var dialogLayout=dialog.GetComponent<LayoutElement>();
                if(dialogLayout==null)dialogLayout=dialog.AddComponent<LayoutElement>();
                dialogLayout.ignoreLayout=true;
                var backdrop=new GameObject("DUIPART|"+info.Id+"|backdrop",typeof(RectTransform),typeof(LayoutElement),typeof(Image),typeof(CanvasGroup));
                backdrop.transform.SetParent(root.transform,false);
                var br=(RectTransform)backdrop.transform;
                HorizonLayout.Stretch(br);br.offsetMin=br.offsetMax=Vector2.zero;
                backdrop.GetComponent<LayoutElement>().ignoreLayout=true;
                var dim=backdrop.GetComponent<Image>();
                dim.color=new Color(0,0,0,NativeModal.Dim(info));dim.raycastTarget=true;
                var close=r.Doc.Nodes.Where(n=>n.Get("close-modal")==info.Id).Select(n=>objects[n.Index].GetComponent<Button>()).ToList();
                if(info.Dismissable)
                {
                    var button=backdrop.AddComponent<Button>();
                    button.targetGraphic=dim;button.transition=Selectable.Transition.None;
                    var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
                    close.Add(button);
                }
                backdrop.transform.SetAsLastSibling();dialog.transform.SetAsLastSibling();
                var p=new ModalPlan
                {
                    Root=root, Dialog=Gate(dialog), Backdrop=Gate(backdrop), Cascade=cascade,
                    OpenButtons=r.Doc.Nodes.Where(n=>n.Get("open-modal")==info.Id).Select(n=>objects[n.Index].GetComponent<Button>()).ToArray(),
                    CloseButtons=close.ToArray(), StartOpen=info.StartOpen, Dismissable=info.Dismissable, Duration=NativeModal.Duration(info)
                };
                var initial=NativeModal.InitialFocus(r,info.Node);
                if(initial!=null)
                {
                    p.InitialFocus=objects[initial.Index].GetComponent<Selectable>();
                    if(p.InitialFocus==null)throw new InvalidOperationException("initial-focus control was not built: "+initial.Id);
                }
                p.FitViewport=NativeModal.FitViewport(info);p.Margin=NativeModal.Margin(info);
                p.Alignment=NativeModal.Alignment(info);p.Flip=NativeModal.Flip(info);
                p.PreferredSize=new Vector2(r.Styles[info.Node.Index].Width.Value,r.Styles[info.Node.Index].Height.Value);
                var motionStyle=r.Styles[info.Node.Index];
                p.ScaleFactor=NativeLifecycle.ScaleFactor(motionStyle);
                p.ScaleOrigin=NativeLifecycle.Origin(motionStyle);
                p.SlideOffset=new Vector2(NativeLifecycle.SlideX(motionStyle),NativeLifecycle.SlideY(motionStyle));
                NativeModal.Motion(info,motionStyle,true,out p.EnterDuration,out p.EnterEffect,out p.EnterEase);
                NativeModal.Motion(info,r.Styles[info.Node.Index],false,out p.ExitDuration,out p.ExitEffect,out p.ExitEase);
                if(info.Node.HasAttribute("modal-text-to"))
                {
                    TMPro.TMP_Text Text(string id)=>objects[r.Doc.FindById(id).Index].GetComponent<TMPro.TMP_Text>();
                    p.TextTargets=NativeModal.TextIds(info.Node,"modal-text-to").Select(Text).ToArray();
                    p.TextSources=r.Doc.Nodes.Where(n=>n.Get("open-modal")==info.Id)
                        .SelectMany(n=>NativeModal.TextIds(n,"modal-text-from")).Select(Text).ToArray();
                    if(p.TextTargets.Any(t=>t==null)||p.TextSources.Any(t=>t==null))
                        throw new InvalidOperationException("Contextual overlay text targets were not built: "+info.Id);
                }
                if(NativeModal.Anchored(info))
                {
                    p.PopupAnchors=p.OpenButtons.Select(b=>(RectTransform)b.transform).ToArray();
                    p.PopupAnchor=p.PopupAnchors.Length==1?p.PopupAnchors[0]:null;
                    p.PopupSide=NativeModal.Side(info);p.PopupGap=NativeModal.Gap(info);
                    var rect=(RectTransform)dialog.transform;
                    rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                    rect.sizeDelta=new Vector2(r.Styles[info.Node.Index].Width.Value,r.Styles[info.Node.Index].Height.Value);
                    rect.anchoredPosition3D=Vector3.zero;
                }
                p.Contents=LifecycleBaker.BuildPlan(r,objects,info.Node);
                plans.Add(info,p);
            }
            foreach(var info in r.Info.Modals)
            {
                var p=plans[info];
                var parent=NativeModal.Parent(r,info);
                p.ParentDialog=parent==null?null:plans[parent].Dialog;
                p.PeerDialogs=r.Info.Modals.Where(m=>m!=info&&NativeModal.Parent(r,m)==parent).Select(m=>plans[m].Dialog).ToArray();
                p.Underlying=parent==null?content:new[]{plans[parent].Dialog,plans[parent].Backdrop};
                p.UnderlyingInteractable=p.Underlying.Select(g=>g.interactable).ToArray();
                p.UnderlyingRaycasts=p.Underlying.Select(g=>g.blocksRaycasts).ToArray();
                SetInitial(p);
                if(backend==PresentationBackend.Animator){BakeAnimator(ctx,p,info.Id);continue;}
                var adapter=ViewLifecycleBackend.Find(backend);
                if(adapter==null)throw new InvalidOperationException("Install the optional "+backend+" presentation backend package.");
                adapter.BakeModal(ctx,p);
            }
        }

        static void SetInitial(ModalPlan p)
        {
            foreach(var group in new[]{p.Dialog,p.Backdrop})
            {
                group.alpha=p.StartOpen?1:0;
                group.interactable=p.StartOpen;group.blocksRaycasts=p.StartOpen;
                group.gameObject.SetActive(p.StartOpen);
            }
            if(p.Cascade)return; // Closed siblings must not modify another overlay's gate.
            for(int i=0;i<p.Underlying.Length;i++)
            {
                p.Underlying[i].interactable=!p.StartOpen&&p.UnderlyingInteractable[i];
                p.Underlying[i].blocksRaycasts=!p.StartOpen&&p.UnderlyingRaycasts[i];
            }
        }

        static AnimationCurve Step(float start,float end,float duration)
        {
            var c=new AnimationCurve(new Keyframe(0,start),new Keyframe(duration,end));
            for(int i=0;i<c.length;i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(c,i,AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(c,i,AnimationUtility.TangentMode.Constant);
            }
            return c;
        }

        static void BakeAnimator(AssetImportContext ctx,ModalPlan p,string id)
        {
            string prefix="modal-"+id+"-";
            T Add<T>(string name,T obj) where T:UnityEngine.Object
            {obj.name=prefix+name;ctx.AddObjectToAsset(obj.name,obj);return obj;}
            void Bind(AnimationClip c,Component target,Type type,string property,AnimationCurve curve)
                =>AnimationUtility.SetEditorCurve(c,EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(target.transform,p.Root.transform),type,property),curve);
            AnimationClip Clip(bool from,bool to)
            {
                bool moving=from!=to;
                float seconds=to?p.EnterDuration:p.ExitDuration;
                float childTime=p.Contents==null?0:to?p.Contents.EnterTime:p.Contents.ExitTime;
                float delay=moving&&!to?childTime:0;
                float time=moving?Mathf.Max(1f/60,Mathf.Max(to?childTime:0,delay+seconds)):1f/60;
                int effect=to?p.EnterEffect:p.ExitEffect,ease=to?p.EnterEase:p.ExitEase;
                var c=new AnimationClip{frameRate=60};
                foreach(var group in new[]{p.Dialog,p.Backdrop})
                {
                    Bind(c,group,typeof(GameObject),"m_IsActive",Step(from||to?1:0,to?1:0,time));
                    Bind(c,group,typeof(CanvasGroup),"m_Alpha",moving&&seconds==0?Step(to?1:from?1:0,to?1:0,time):LifecycleBaker.Curve(from?1:0,to?1:0,delay,moving?seconds:time,ease,time));
                    Bind(c,group,typeof(CanvasGroup),"m_Interactable",Step(!moving&&to?1:0,to?1:0,time));
                    Bind(c,group,typeof(CanvasGroup),"m_BlocksRaycasts",Step(from||to?1:0,to?1:0,time));
                }
                var rect=(RectTransform)p.Dialog.transform;
                if(((p.EnterEffect|p.ExitEffect)&1)!=0)
                {
                    var scale=rect.localScale;
                    foreach(var axis in new[]{"x","y","z"})
                    {
                        float v=axis=="x"?scale.x:axis=="y"?scale.y:scale.z;
                        float a=moving&&to&&(effect&1)!=0?v*p.ScaleFactor:v;
                        float b=moving&&!to&&(effect&1)!=0?v*p.ScaleFactor:v;
                        Bind(c,rect,typeof(Transform),"m_LocalScale."+axis,LifecycleBaker.Curve(a,b,delay,moving?seconds:time,ease,time));
                    }
                }
                if(((p.EnterEffect|p.ExitEffect)&2)!=0 || (p.ScaleOrigin>=0&&((p.EnterEffect|p.ExitEffect)&1)!=0))
                {
                    var hidden=(effect&2)!=0?p.SlideOffset:Vector2.zero;
                    if((effect&1)!=0)hidden+=LifecycleBaker.OriginOffset(rect,p.ScaleOrigin,p.ScaleFactor);
                    foreach(var axis in new[]{"x","y"})
                    {
                        float v=axis=="x"?rect.anchoredPosition.x:rect.anchoredPosition.y;
                        float offset=axis=="x"?hidden.x:hidden.y;
                        float a=moving&&to?v+offset:v;
                        float b=moving&&!to?v+offset:v;
                        Bind(c,rect,typeof(RectTransform),"m_AnchoredPosition."+axis,LifecycleBaker.Curve(a,b,delay,moving?seconds:time,ease,time));
                    }
                }
                LifecycleBaker.BindScoped(c,p.Root,p.Contents,moving,to,0,time);
                for(int i=0;i<p.Underlying.Length;i++)
                {
                    var g=p.Underlying[i];
                    Bind(c,g,typeof(CanvasGroup),"m_Interactable",Step(!moving&&!to&&p.UnderlyingInteractable[i]?1:0,!to&&p.UnderlyingInteractable[i]?1:0,time));
                    Bind(c,g,typeof(CanvasGroup),"m_BlocksRaycasts",Step(!moving&&!to&&p.UnderlyingRaycasts[i]?1:0,!to&&p.UnderlyingRaycasts[i]?1:0,time));
                }
                return c;
            }
            AnimatorState State(string name,bool from,bool to)
                =>Add("state-"+name,new AnimatorState{motion=Add("clip-"+name,Clip(from,to)),writeDefaultValues=false});
            var closed=State("closed",false,false);var opening=State("opening",false,true);
            var opened=State("opened",true,true);var closing=State("closing",true,false);
            string openTrigger="ModalOpen_"+id, closeTrigger="ModalClose_"+id;
            AnimatorStateTransition Trigger(string name,string parameter,AnimatorState destination)
            {
                var t=Add(name,new AnimatorStateTransition{destinationState=destination,hasExitTime=false,hasFixedDuration=true,duration=0});
                t.AddCondition(AnimatorConditionMode.If,0,parameter);return t;
            }
            AnimatorStateTransition Finish(string name,AnimatorState destination)
                =>Add(name,new AnimatorStateTransition{destinationState=destination,hasExitTime=true,exitTime=1,hasFixedDuration=true,duration=0});
            closed.transitions=new[]{Trigger("open",openTrigger,opening),Trigger("already-closed",closeTrigger,closed)};
            opened.transitions=new[]{Trigger("close",closeTrigger,closing),Trigger("already-open",openTrigger,opened)};
            opening.transitions=new[]{Finish("finish-open",opened)};
            closing.transitions=new[]{Finish("finish-close",closed)};
            var machine=Add("machine",new AnimatorStateMachine());
            var states=new[]{closed,opening,opened,closing};
            machine.states=states.Select((state,i)=>new ChildAnimatorState{state=state,position=new Vector3(220+i*180,100,0)}).ToArray();
            machine.defaultState=p.StartOpen?opened:closed;
            var animator=p.Root.GetComponent<Animator>();
            AnimatorController controller;
            bool newAnimator=animator==null;
            if(newAnimator)
            {
                controller=Add("controller",new AnimatorController());
                animator=p.Root.AddComponent<Animator>();
                animator.applyRootMotion=false;animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            }
            else
            {
                // Lifecycle owns the existing root Animator; add a disjoint layer.
                controller=animator.runtimeAnimatorController as AnimatorController;
                if(controller==null)throw new InvalidOperationException("Cannot add modal presentation to an external Animator controller.");
            }
            controller.parameters=(controller.parameters??Array.Empty<AnimatorControllerParameter>()).Concat(new[]{
                new AnimatorControllerParameter{name=openTrigger,type=AnimatorControllerParameterType.Trigger},
                new AnimatorControllerParameter{name=closeTrigger,type=AnimatorControllerParameterType.Trigger}
            }).ToArray();
            controller.layers=(controller.layers??Array.Empty<AnimatorControllerLayer>()).Concat(new[]{
                new AnimatorControllerLayer{name=prefix+"visibility",stateMachine=machine,defaultWeight=1,blendingMode=AnimatorLayerBlendingMode.Override}
            }).ToArray();
            // An empty controller is invalid at assignment. Complete its graph first.
            if(newAnimator)animator.runtimeAnimatorController=controller;
            foreach(var button in p.OpenButtons)UnityEventTools.AddStringPersistentListener(button.onClick,animator.SetTrigger,openTrigger);
            foreach(var button in p.CloseButtons)UnityEventTools.AddStringPersistentListener(button.onClick,animator.SetTrigger,closeTrigger);
        }
    }
}
