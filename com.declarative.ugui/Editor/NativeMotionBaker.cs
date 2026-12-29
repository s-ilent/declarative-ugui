// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using Armagan.AUI.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DeclarativeUGUI.Editor
{
    /// <summary>Lower resolved AUI state styles to native Selectable Animator states.
    /// All generated assets belong to the .aui artifact; no asset writes or custom
    /// runtime component. One controller owns each independent hit region.</summary>
    internal static class NativeMotionBaker
    {
        static readonly string[] States={"normal","hover","pressed","selected","disabled"};
        static readonly string[] Triggers={"Normal","Highlighted","Pressed","Selected","Disabled"};
        internal static void Bake(AssetImportContext ctx,AuiCompileResult result,Dictionary<int,GameObject> objects)
        {
            // Build all transient graphs first. Register only after successful lowering.
            var assets=new List<KeyValuePair<string,Object>>();
            void Add(string key,Object asset){asset.name=key;assets.Add(new KeyValuePair<string,Object>(key,asset));}
            try
            {
                foreach(var n in result.Doc.Nodes)
                {
                    bool button=NativeMotion.Button(n);
                    if(!button && !(NativeMotion.HasFrames(n)&&NativeMotion.Owner(n)==null))continue;
                    var owner=objects[n.Index];
                    var targets=button?result.Doc.Nodes.Where(t=>NativeMotion.Owner(t)==n).ToArray():new[]{n};
                    // Prepare components for state-only opacity and authored base scale.
                    foreach(var target in targets)
                    {
                        var go=objects[target.Index];var style=result.Styles[target.Index];
                        if(NativeMotion.Properties(style).Contains("opacity"))
                        {
                            var group=go.GetComponent<CanvasGroup>();
                            // Unity's missing-component sentinel compares equal to null but is not CLR null.
                            if(group==null)group=go.AddComponent<CanvasGroup>();
                            group.alpha=style.Opacity;
                        }
                        if(style.Has("scale")||NativeMotion.Properties(style).Contains("scale"))go.transform.localScale=Vector3.one*style.Scale;
                    }
                    string key="motion-"+n.Id;
                    var controller=new AnimatorController();Add(key+"-controller",controller);
                    var machine=new AnimatorStateMachine{hideFlags=HideFlags.HideInHierarchy};Add(key+"-machine",machine);
                    var children=new List<ChildAnimatorState>();
                    var transitions=new List<AnimatorStateTransition>();
                    int count=button?States.Length:1;
                    AnimationClip initial=null;AnimatorState initialState=null;
                    for(int i=0;i<count;i++)
                    {
                        string state=States[i], trigger=Triggers[i];
                        var clip=new AnimationClip{frameRate=60};Add(key+"-clip-"+state,clip);
                        float cycle=0;
                        foreach(var target in targets)
                        {
                            var go=objects[target.Index];var style=result.Styles[target.Index];
                            string path=AnimationUtility.CalculateTransformPath(go.transform,owner.transform);
                            WriteProperties(ctx.assetPath,clip,go,path,target,style,state);
                            if(NativeMotion.HasFrames(target))
                            {
                                var image=go.GetComponent<Image>();
                                var binding=EditorCurveBinding.PPtrCurve(path,typeof(Image),"m_Sprite");
                                var frames=NativeMotion.Frames(target);
                                if(NativeMotion.Plays(target,state))
                                {
                                    float fps=NativeMotion.FrameRate(target), period=frames.Length/fps;
                                    if(cycle!=0&&Mathf.Abs(cycle-period)>.0001f)throw new InvalidOperationException("All sequences active in a single button state must have the same cycle duration: "+n.Id+" :"+state);
                                    cycle=period;
                                    var keys=new ObjectReferenceKeyframe[frames.Length+1];
                                    for(int j=0;j<=frames.Length;j++)keys[j]=new ObjectReferenceKeyframe{time=j/fps,value=AuthoringCompiler.LoadSprite(ctx.assetPath,frames[j%frames.Length])};
                                    AnimationUtility.SetObjectReferenceCurve(clip,binding,keys);
                                }
                                else Sprite(clip,path,image.sprite);
                            }
                        }
                        if(AnimationUtility.GetCurveBindings(clip).Length==0&&AnimationUtility.GetObjectReferenceCurveBindings(clip).Length==0)
                            throw new InvalidOperationException("Animation state has no curves: "+n.Id+" :"+state);
                        if(cycle>0)
                        {
                            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);
                        }
                        var animState=new AnimatorState{motion=clip,writeDefaultValues=false,hideFlags=HideFlags.HideInHierarchy};Add(key+"-state-"+state,animState);animState.name=trigger;
                        children.Add(new ChildAnimatorState{state=animState,position=new Vector3(240,60+65*i,0)});
                        bool start=i==0||(button&&!owner.GetComponent<Button>().interactable&&state=="disabled");
                        if(start){initialState=animState;initial=clip;}
                        if(button)
                        {
                            var transition=new AnimatorStateTransition{hideFlags=HideFlags.HideInHierarchy,destinationState=animState,hasExitTime=false,hasFixedDuration=true,duration=NativeMotion.Duration(result.Styles[n.Index]),canTransitionToSelf=true,interruptionSource=TransitionInterruptionSource.SourceThenDestination,orderedInterruption=false};
                            transition.AddCondition(AnimatorConditionMode.If,0,trigger);Add(key+"-transition-"+state,transition);transitions.Add(transition);
                        }
                    }
                    machine.states=children.ToArray();
                    machine.defaultState=initialState;
                    machine.anyStateTransitions=transitions.ToArray();
                    controller.layers=new[]{new AnimatorControllerLayer{name="Presentation",stateMachine=machine,defaultWeight=1}};
                    if(button)controller.parameters=Triggers.Select(t=>new AnimatorControllerParameter{name=t,type=AnimatorControllerParameterType.Trigger}).ToArray();
                    // Imported preview displays the correct initial pose even outside Play Mode.
                    initial?.SampleAnimation(owner,0);
                    var animator=owner.AddComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
                    animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    if(button)
                    {
                        var control=owner.GetComponent<Button>();
                        control.animationTriggers=new AnimationTriggers{normalTrigger=Triggers[0],highlightedTrigger=Triggers[1],pressedTrigger=Triggers[2],selectedTrigger=Triggers[3],disabledTrigger=Triggers[4]};
                        control.transition=Selectable.Transition.Animation;
                    }
                }
            }
            catch
            {
                // Only unregistered transient objects are ours to destroy.
                foreach(var item in assets)if(item.Value!=null&&!EditorUtility.IsPersistent(item.Value))Object.DestroyImmediate(item.Value);
                throw;
            }
            foreach(var item in assets)ctx.AddObjectToAsset(item.Key,item.Value);
        }
        static void WriteProperties(string source,AnimationClip clip,GameObject go,string path,AuiNode node,AuiResolvedStyle style,string state)
        {
            foreach(var property in NativeMotion.Properties(style))
            {
                var value=style.GetState(state,property);
                switch(property)
                {
                    case "opacity":
                        Float(clip,path,typeof(CanvasGroup),"m_Alpha",value!=null&&AuiNum.TryParse(value,out var alpha)?alpha:style.Opacity);break;
                    case "scale":
                        float scale=value!=null&&AuiNum.TryParse(value,out var factor)?factor:style.Scale;
                        foreach(var axis in new[]{"x","y","z"})Float(clip,path,typeof(Transform),"m_LocalScale."+axis,scale);break;
                    case "color":
                        var label=go.GetComponent<TextMeshProUGUI>();string labelPath=path;
                        if(label==null)
                        {
                            label=go.transform.Find("DUIPART|"+node.Id+"|label").GetComponent<TextMeshProUGUI>();
                            labelPath=(path.Length==0?"":path+"/")+label.name;
                        }
                        // TMP stores its text colour in m_fontColor, unlike ordinary Graphic.m_Color.
                        var color=style.Color("color",out var baseColor)?ToColor(baseColor):Color.white;
                        if(value!=null&&AuiColor.TryParse(value,out var textColor))color=ToColor(textColor);
                        ColorCurves(clip,labelPath,typeof(TextMeshProUGUI),"m_fontColor",color);break;
                    case "background":
                        var image=go.GetComponent<Image>();
                        // Read authored normal values, never the preview state sampled later.
                        var tint=image.color;var sprite=image.sprite;
                        if(value!=null&&AuiBackground.TryParse(value,out var bg))
                        {
                            tint=bg.IsNone?Color.clear:ToColor(bg.Color);
                            if(node.Tag!="image")sprite=bg.IsNone||bg.Sprite==null?null:AuthoringCompiler.LoadSprite(source,bg.Sprite);
                        }
                        tint=SdfPanelMaterials.StateTint(style,state,tint);
                        ColorCurves(clip,path,typeof(Image),"m_Color",tint);
                        // Keep animated Image.src sequences as the sole sprite writer on image elements.
                        if(node.Tag!="image"&&!AuiSdfMorph.Uses(style))Sprite(clip,path,sprite);
                        break;
                }
            }
        }
        static Color ToColor(AuiColor c)=>new Color(c.R,c.G,c.B,c.A);
        static void ColorCurves(AnimationClip clip,string path,Type type,string prop,Color c)
        {
            Float(clip,path,type,prop+".r",c.r);Float(clip,path,type,prop+".g",c.g);Float(clip,path,type,prop+".b",c.b);Float(clip,path,type,prop+".a",c.a);
        }
        static void Float(AnimationClip clip,string path,Type type,string property,float value)
            =>AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,type,property),AnimationCurve.Constant(0,1f/60,value));
        static void Sprite(AnimationClip clip,string path,Sprite sprite)
            =>AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve(path,typeof(Image),"m_Sprite"),new[]{new ObjectReferenceKeyframe{time=0,value=sprite},new ObjectReferenceKeyframe{time=1f/60,value=sprite}});
    }
}
