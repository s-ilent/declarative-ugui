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
    public enum PresentationBackend { Animator, VRCTween, LitMotion }
    // Only compile-time data; neither tween package is referenced by the base package.
    public sealed class LifecyclePlan
    {
        public GameObject Root;
        public CanvasGroup Gate;
        public float GateAlpha;
        public CanvasGroup[] Targets;
        public float[] Alpha, EnterDuration, ExitDuration, EnterDelay, ExitDelay;
        public Vector3[] Scale;
        public float[] ScaleFactor;
        public bool[] EnterScale, ExitScale;
        public int[] EnterEase, ExitEase;
        public Button[] ExitButtons;
        public float EnterTime, ExitTime;
        public bool Scoped;
    }
    public abstract class ViewLifecycleBackend
    {
        public abstract PresentationBackend Kind {get;}
        public abstract void Bake(AssetImportContext ctx,LifecyclePlan plan);
        public virtual void BakePages(AssetImportContext ctx,PageGroupPlan plan)
            =>throw new InvalidOperationException("The installed "+Kind+" adapter does not support page navigation. Update the adapter package.");
        public virtual void BakeNotice(AssetImportContext ctx,NoticePlan plan)
            =>throw new InvalidOperationException("The installed "+Kind+" adapter does not support timed notifications. Update the adapter package.");
        public virtual void BakeDisclosure(AssetImportContext ctx,DisclosurePlan plan)
            =>throw new InvalidOperationException("The installed "+Kind+" adapter does not support animated disclosure. Update the adapter package.");
        public virtual void BakeModal(AssetImportContext ctx,ModalPlan plan)
            =>throw new InvalidOperationException("The installed "+Kind+" adapter does not support modal presentation. Update the adapter package.");
        public virtual void Prepare(string path) { }
        public virtual bool NeedsPreparation => false;
        public static ViewLifecycleBackend Find(PresentationBackend kind)
        {
            var matches=TypeCache.GetTypesDerivedFrom<ViewLifecycleBackend>().Where(t=>!t.IsAbstract)
                .Select(t=>(ViewLifecycleBackend)Activator.CreateInstance(t)).Where(t=>t.Kind==kind).ToArray();
            if(matches.Length>1)throw new InvalidOperationException("Duplicate presentation backend: "+kind);
            return matches.FirstOrDefault();
        }
    }
    internal static class LifecycleBaker
    {
        internal static void Bake(AssetImportContext ctx,AuiCompileResult r,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            var plan=BuildPlan(r,objects,r.Doc.Root,false);
            if(plan==null)return;
            if(backend==PresentationBackend.Animator){BakeAnimator(ctx,plan);return;}
            var adapter=ViewLifecycleBackend.Find(backend);
            if(adapter==null)throw new InvalidOperationException("Install the optional "+backend+" presentation backend package.");
            adapter.Bake(ctx,plan);
        }
        internal static LifecyclePlan BuildPlan(AuiCompileResult r,Dictionary<int,GameObject> objects,AuiNode scope,bool scoped=true)
        {
            var tracks=NativeLifecycle.Build(r,scoped?scope:null).ToArray();if(tracks.Length==0)return null;
            CanvasGroup Group(GameObject go)
            {
                var group=go.GetComponent<CanvasGroup>();
                return group!=null?group:go.AddComponent<CanvasGroup>();
            }
            var root=objects[scope.Index];var gate=Group(root);
            bool reduced=NativeLifecycle.Reduced(scope);
            var plan=new LifecyclePlan{
                Root=root,Gate=gate,GateAlpha=gate.alpha,Scoped=scoped,
                Targets=tracks.Select(t=>Group(objects[t.Node.Index])).ToArray(),
                Alpha=tracks.Select(t=>r.Styles[t.Node.Index].Opacity).ToArray(),
                Scale=tracks.Select(t=>objects[t.Node.Index].transform.localScale).ToArray(),
                ScaleFactor=tracks.Select(t=>NativeLifecycle.ScaleFactor(r.Styles[t.Node.Index])).ToArray(),
                EnterDuration=tracks.Select(t=>!reduced&&t.HasEnter?t.Enter.Duration:0).ToArray(),
                ExitDuration=tracks.Select(t=>!reduced&&t.HasExit?t.Exit.Duration:0).ToArray(),
                EnterDelay=tracks.Select(t=>!reduced&&t.HasEnter?t.EnterDelay:0).ToArray(),
                ExitDelay=tracks.Select(t=>!reduced&&t.HasExit?t.ExitDelay:0).ToArray(),
                EnterScale=tracks.Select(t=>!reduced&&t.Enter.Property=="fade-scale").ToArray(),
                ExitScale=tracks.Select(t=>!reduced&&t.Exit.Property=="fade-scale").ToArray(),
                EnterEase=tracks.Select(t=>NativeLifecycle.EaseIndex(t.Enter.Ease)).ToArray(),
                ExitEase=tracks.Select(t=>NativeLifecycle.EaseIndex(t.Exit.Ease)).ToArray(),
                EnterTime=tracks.Max(t=>!reduced&&t.HasEnter?t.EnterDelay+t.Enter.Duration:0),
                ExitTime=tracks.Max(t=>!reduced&&t.HasExit?t.ExitDelay+t.Exit.Duration:0),
                ExitButtons=scoped?Array.Empty<Button>():r.Doc.Nodes.Where(n=>n.Get("motion-action")=="exit").Select(n=>objects[n.Index].GetComponent<Button>()).ToArray()
            };
            return plan;
        }
        // Bind only descendant channels; root gate, active state and timing remain owned by the pair.
        // Stable clips restore authored poses even after an interrupted animation.
        internal static void BindScoped(AnimationClip clip,GameObject root,LifecyclePlan plan,bool moving,bool enter,float delay,float end)
        {
            if(plan==null)return;
            for(int i=0;i<plan.Targets.Length;i++)
            {
                var target=plan.Targets[i];
                string path=AnimationUtility.CalculateTransformPath(target.transform,root.transform);
                float duration=moving?(enter?plan.EnterDuration[i]:plan.ExitDuration[i]):0;
                float start=duration>0?delay+(enter?plan.EnterDelay[i]:plan.ExitDelay[i]):0;
                int ease=enter?plan.EnterEase[i]:plan.ExitEase[i];
                Set(clip,path,typeof(CanvasGroup),"m_Alpha",Curve(enter&&duration>0?0:plan.Alpha[i],!enter&&duration>0?0:plan.Alpha[i],start,duration,ease,end));
                if(plan.EnterScale[i]||plan.ExitScale[i])
                {
                    bool scaled=duration>0&&(enter?plan.EnterScale[i]:plan.ExitScale[i]);
                    var scale=plan.Scale[i];
                    foreach(var axis in new[]{"x","y","z"})
                    {
                        float v=axis=="x"?scale.x:axis=="y"?scale.y:scale.z;
                        Set(clip,path,typeof(Transform),"m_LocalScale."+axis,Curve(enter&&scaled?v*plan.ScaleFactor[i]:v,!enter&&scaled?v*plan.ScaleFactor[i]:v,start,duration,ease,end));
                    }
                }
            }
        }
        // A hidden-end pose keeps the selected local point stationary while scaling.
        // Animator samples the imported rect; tween adapters evaluate the live rect.
        internal static Vector2 OriginOffset(RectTransform rect,int origin,float factor)
        {
            if(origin<0)return Vector2.zero;
            var point=Vector2.Scale(new Vector2(NativeLifecycle.OriginX(origin),NativeLifecycle.OriginY(origin))-rect.pivot,rect.rect.size);
            var delta=rect.localRotation*Vector3.Scale(new Vector3(point.x,point.y,0),rect.localScale)*(1-factor);
            return new Vector2(delta.x,delta.y);
        }
        // Piecewise linear samples approximate the selected ease at 120 Hz.
        // Hold during the delay, including the initial key. Curves never drive layout geometry.
        internal static AnimationCurve Curve(float from,float to,float delay,float duration,int ease,float end)
        {
            var keys=new List<Keyframe>{new Keyframe(0,from)};
            if(delay>0)keys.Add(new Keyframe(delay,from));
            if(duration>0)
            {
                int steps=Mathf.Max(1,Mathf.CeilToInt(duration*120));
                for(int i=1;i<=steps;i++){float t=(float)i/steps;keys.Add(new Keyframe(delay+duration*t,Mathf.LerpUnclamped(from,to,NativeLifecycle.Evaluate(ease,t))));}
            }
            else keys[0]=new Keyframe(0,to);
            if(end>keys[keys.Count-1].time)keys.Add(new Keyframe(end,to));
            var c=new AnimationCurve(keys.ToArray());
            for(int i=0;i<c.length;i++){AnimationUtility.SetKeyLeftTangentMode(c,i,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(c,i,AnimationUtility.TangentMode.Linear);}
            return c;
        }
        static void Set(AnimationClip clip,string path,Type type,string prop,AnimationCurve curve)=>AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,type,prop),curve);
        static AnimationCurve Step(float start,float finish,float t)
        {
            var curve=new AnimationCurve(new Keyframe(0,start),new Keyframe(t,finish));
            for(int i=0;i<curve.length;i++){AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Constant);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Constant);}return curve;
        }
        static AnimationClip Clip(LifecyclePlan p,bool enter)
        {
            float end=Mathf.Max(1f/60,enter?p.EnterTime:p.ExitTime);
            var clip=new AnimationClip{frameRate=60};
            bool gateTrack=false;
            for(int i=0;i<p.Targets.Length;i++)
            {
                var target=p.Targets[i];string path=AnimationUtility.CalculateTransformPath(target.transform,p.Root.transform);
                float duration=enter?p.EnterDuration[i]:p.ExitDuration[i],delay=enter?p.EnterDelay[i]:p.ExitDelay[i];
                int ease=enter?p.EnterEase[i]:p.ExitEase[i];
                var a=enter?Curve(duration>0?0:p.Alpha[i],p.Alpha[i],delay,duration,ease,end):Curve(p.Alpha[i],duration>0?0:p.Alpha[i],delay,duration,ease,end);
                if(target==p.Gate){gateTrack=true;if(!enter&&duration==0)a=Step(p.GateAlpha,0,end);}
                Set(clip,path,typeof(CanvasGroup),"m_Alpha",a);
                if(p.EnterScale[i]||p.ExitScale[i])
                {
                    var scale=p.Scale[i];bool scaled=enter?p.EnterScale[i]:p.ExitScale[i];
                    foreach(var axis in new[]{"x","y","z"})
                    {
                        float v=axis=="x"?scale.x:axis=="y"?scale.y:scale.z;
                        Set(clip,path,typeof(Transform),"m_LocalScale."+axis,Curve(enter&&scaled?v*p.ScaleFactor[i]:v,!enter&&scaled?v*p.ScaleFactor[i]:v,delay,duration,ease,end));
                    }
                }
            }
            if(!gateTrack)Set(clip,"",typeof(CanvasGroup),"m_Alpha",enter?Curve(p.GateAlpha,p.GateAlpha,0,0,0,end):Step(p.GateAlpha,0,end));
            foreach(var prop in new[]{"m_Interactable","m_BlocksRaycasts"})Set(clip,"",typeof(CanvasGroup),prop,Step(0,enter?1:0,end));
            return clip;
        }
        static void BakeAnimator(AssetImportContext ctx,LifecyclePlan p)
        {
            T Add<T>(string name,T obj) where T:UnityEngine.Object{obj.name="lifecycle-"+name;ctx.AddObjectToAsset(obj.name,obj);return obj;}
            var enter=Add("enter",Clip(p,true));var exit=Add("exit",Clip(p,false));
            var controller=Add("controller",new AnimatorController());
            var machine=Add("machine",new AnimatorStateMachine());
            var opening=Add("opening",new AnimatorState{motion=enter,writeDefaultValues=false});
            var closing=Add("closing",new AnimatorState{motion=exit,writeDefaultValues=false});
            // Non-looping states hold their final pose, but no transition replays them until triggered.
            machine.states=new[]{new ChildAnimatorState{state=opening,position=new Vector3(240,80,0)},new ChildAnimatorState{state=closing,position=new Vector3(240,160,0)}};
            machine.defaultState=opening;
            AnimatorStateTransition Trigger(string name,AnimatorState dest)
            {
                var t=Add("trigger-"+name,new AnimatorStateTransition{destinationState=dest,hasExitTime=false,hasFixedDuration=true,duration=0,canTransitionToSelf=true});
                t.AddCondition(AnimatorConditionMode.If,0,name);return t;
            }
            machine.anyStateTransitions=new[]{Trigger("Enter",opening),Trigger("Exit",closing)};
            controller.parameters=new[]{new AnimatorControllerParameter{name="Enter",type=AnimatorControllerParameterType.Trigger},new AnimatorControllerParameter{name="Exit",type=AnimatorControllerParameterType.Trigger}};
            controller.layers=new[]{new AnimatorControllerLayer{name="Lifecycle",stateMachine=machine,defaultWeight=1}};
            var animator=p.Root.AddComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            foreach(var button in p.ExitButtons)UnityEventTools.AddStringPersistentListener(button.onClick,animator.SetTrigger,"Exit");
            // Keep the imported editor preview fully visible. Runtime begins in Enter.
        }
    }
}
