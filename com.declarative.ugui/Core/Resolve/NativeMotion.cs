// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;

namespace Armagan.AUI.Core
{
    /// <summary>Compile-time contract for the editor-only Animator lowering. The
    /// values and state dictionaries are the original AUI cascade, not a second parser.</summary>
    public static class NativeMotion
    {
        public static readonly string[] Attributes = { "animate", "state-owner", "frames", "frame-rate", "frame-state" };
        public static bool Button(AuiNode n) => n.Tag=="button" && n.Get("animate")=="true";
        public static bool HasFrames(AuiNode n) => n.HasAttribute("frames");
        public static bool UsesMotion(AuiNode n) => Attributes.Any(n.HasAttribute);
        public static AuiNode Owner(AuiNode n)
        {
            if(Button(n))return n;
            if(NativeTooltip.IsTooltip(n))return n.Parent!=null&&Button(n.Parent)?n.Parent:null;
            if(n.Get("state-owner")!="button")return null;
            for(var p=n.Parent;p!=null;p=p.Parent)if(p.Tag=="button")return Button(p)?p:null;
            return null;
        }
        public static string[] Frames(AuiNode n) => (n.Get("frames")??"").Split(';').Select(v=>v.Trim()).ToArray();
        public static float FrameRate(AuiNode n) => AuiNum.TryParse(n.Get("frame-rate")??"12",out var v)?v:0;
        public static bool Plays(AuiNode n,string state) => n.Get("frame-state","all")=="all" || n.Get("frame-state")==state;
        public static IEnumerable<string> Properties(AuiResolvedStyle s) => s.States.Values.SelectMany(v=>v.Keys).Select(k=>AuiSdfMorph.IsProperty(k)?"background":k).Distinct(StringComparer.Ordinal).OrderBy(k=>k,StringComparer.Ordinal);
        public static float Duration(AuiResolvedStyle s) => s.TransitionFor("all",out var seconds,out _)?seconds:0;
        static void Error(AuiCompileResult r,AuiNode n,string text) => r.Diagnostics.Error("DUI025",text,n.Line,n.Column,n.Tag.Length+1);
        public static void Validate(AuiCompileResult r,AuiNode n,AuiResolvedStyle s)
        {
            var owner=Owner(n);
            bool frames=HasFrames(n);
            if(n.HasAttribute("animate")&&!Button(n))Error(r,n,"animate=\"true\" is supported on buttons only.");
            if(n.HasAttribute("state-owner")&&(n.Tag=="button"||owner==null))Error(r,n,"state-owner=\"button\" requires an ancestor button with animate=\"true\".");
            if((n.HasAttribute("frame-rate")||n.HasAttribute("frame-state"))&&!frames)Error(r,n,"frame-rate/frame-state require frames.");
            if(s.Has("scale")&&(owner==null||!FiniteRange(s.Scale,.01f,100)))Error(r,n,"Base scale is available on animated targets only (0.01–100).");
            if(owner!=null && n.Tag!="button"&&n.Tag!="image"&&n.Tag!="text"&&n.Tag!="panel"&&n.Tag!="div")Error(r,n,"Animator targets must be button, image, text, panel or div.");
            if(owner!=null&&n.HasAttribute("keep"))Error(r,n,"Animator targets cannot use keep; edit the imported source and use ordinary instance overrides for unanimated properties.");
            if(owner!=null)
            {
                if(owner==n)
                {
                    var transitions=s.Transitions;
                    if(transitions.Count>1||transitions.Any(t=>t.Property!="all"||t.Ease!="linear"||!FiniteRange(t.Duration,0,10)))
                        Error(r,n,"Animated buttons accept one transition: all <duration> linear (0–10 seconds), or none. All targets share the blend time.");
                }
                else if(s.Has("transition"))Error(r,n,"Set transition on the owning animated button, not its targets.");
                foreach(var state in s.States.Values)
                    foreach(var kv in state)
                    {
                        switch(kv.Key)
                        {
                            case "opacity": if(!AuiNum.TryParse(kv.Value,out var alpha)||!FiniteRange(alpha,0,1))Error(r,n,"State opacity must be in 0–1.");break;
                            case "scale": if(!AuiNum.TryParse(kv.Value,out var scale)||!FiniteRange(scale,.01f,100))Error(r,n,"State scale must be in 0.01–100.");break;
                            case "color": if(n.Tag!="text"&&!(n.Tag=="button"&&n.Children.Count==0))Error(r,n,"State color targets text or a literal button caption. Use background for graphic tint.");break;
                            case "border-radius": case "border-width": case "border2-width":
                                // AuiSdfStyle validates the shared material endpoint contract.
                                break;
                            case "background":
                                if(n.Tag=="text"||!AuiBackground.TryParse(kv.Value,out var bg)||bg.HasMaterial||s.Background.HasMaterial||n.HasAttribute("material")||n.Tag=="image"&&bg.Sprite!=null)
                                    Error(r,n,"State background targets an Image; use frame sequences for image sprites. Material/shader switching is unsupported.");
                                break;
                            default: Error(r,n,"Animator state cannot change "+kv.Key+"; use background, color, opacity or scale. Layout properties are not animated.");break;
                        }
                    }
            }
            if(frames)
            {
                if(n.Tag!="image"||n.Get("mode")=="sliced"||Frames(n).Length<2||Frames(n).Length>240||Frames(n).Any(string.IsNullOrWhiteSpace)||!FiniteRange(FrameRate(n),1,60))
                    Error(r,n,"frames requires an image (not sliced), 2–240 semicolon-separated sprite paths and frame-rate 1–60.");
                string state=n.Get("frame-state","all");
                if(state!="all"&&state!="normal"&&!AuiSchema.IsState(state))Error(r,n,"frame-state must be all, normal, hover, pressed, selected or disabled.");
                if(owner==null)
                {
                    if(state!="all")Error(r,n,"A state-specific sequence needs state-owner=\"button\".");
                    for(var p=n.Parent;p!=null;p=p.Parent)if(Button(p)) { Error(r,n,"Sequences inside an animated button need state-owner=\"button\" to avoid nested Animators."); break; }
                    if(n.HasAttribute("keep"))Error(r,n,"Imported sequences cannot use keep.");
                }
            }
        }
        public static void ValidateOwners(AuiCompileResult r)
        {
            foreach(var n in r.Doc.Nodes.Where(Button))
            {
                var targets=r.Doc.Nodes.Where(t=>Owner(t)==n).ToArray();
                if(!targets.Any(t=>HasFrames(t)||r.Styles[t.Index].HasStateRules))
                    Error(r,n,"animate=\"true\" needs at least one state rule or frame sequence on the button or its targets.");
                foreach(var state in new[]{"normal","hover","pressed","selected","disabled"})
                {
                    float period=0;
                    foreach(var t in targets.Where(t=>HasFrames(t)&&Plays(t,state)&&FrameRate(t)>0))
                    {
                        float cycle=Frames(t).Length/FrameRate(t);
                        if(period>0&&Math.Abs(cycle-period)>.0001f)Error(r,t,"Sequences active in the same button state must have equal cycle duration.");
                        period=cycle;
                    }
                }
            }
        }
        static bool FiniteRange(float x,float min,float max)=>!float.IsNaN(x)&&!float.IsInfinity(x)&&x>=min&&x<=max;
    }
}
