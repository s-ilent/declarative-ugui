// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;

namespace Armagan.AUI.Core
{
    // Shared, editor-independent presentation schedule. Times are seconds.
    public static class NativeLifecycle
    {
        public sealed class Track
        {
            public AuiNode Node;
            public AuiTransition Enter, Exit;
            public float EnterDelay, ExitDelay;
            public bool HasEnter => Enter.Property != null;
            public bool HasExit => Exit.Property != null;
        }
        public static bool Uses(AuiNode n,AuiResolvedStyle s) => n.HasAttribute("motion-action") || new[]{"enter","exit","stagger","enter-delay","exit-delay","motion-scale-factor","motion-scale-origin","motion-slide-x","motion-slide-y"}.Any(s.Has);
        // Import-time accessibility preference. Keep the authored tracks for
        // validation and exit action wiring, but collapse their effective schedule.
        public static bool Reduced(AuiNode n)
        {
            if(n==null)return false;
            while(n.Parent!=null)n=n.Parent;
            return n.Get("reduced-motion")=="true";
        }
        public static float EffectiveSeconds(AuiNode n,float seconds)=>Reduced(n)?0f:seconds;
        // -1 is an omitted origin: retain the original layout pivot.
        public static int Origin(AuiResolvedStyle style)=>AuiSchema.IndexOf(AuiSchema.MotionOrigins,style.Get("motion-scale-origin"));
        public static float OriginX(int origin)=>origin==3||origin==5||origin==7?0f:origin==4||origin==6||origin==8?1f:.5f;
        public static float OriginY(int origin)=>origin==1||origin==5||origin==6?1f:origin==2||origin==7||origin==8?0f:.5f;
        public static float ScaleFactor(AuiResolvedStyle style)=>style.Number("motion-scale-factor",.94f);
        public static float SlideX(AuiResolvedStyle style)=>style.Number("motion-slide-x",0f);
        public static float SlideY(AuiResolvedStyle style)=>style.Number("motion-slide-y",-16f);
        internal static bool Read(string value,out AuiTransition t,bool overlay=false)
        {
            t=default;
            if(string.IsNullOrEmpty(value)||value=="none")return true;
            return AuiTransition.TryParse(value,out t,out _) && (t.Property=="fade"||t.Property=="fade-scale"||overlay&&(t.Property=="fade-slide"||t.Property=="fade-scale-slide")) && t.Duration>=.016f&&t.Duration<=10 && !float.IsNaN(t.Duration) && SupportedEase(t.Ease);
        }
        // Nearest presentation root owns descendant tracks; null is the view lifecycle.
        public static AuiNode Scope(AuiNode node)
        {
            for(var p=node.Parent;p!=null;p=p.Parent)
                if(p.Tag=="modal"||p.Tag=="page")return p;
            return null;
        }
        internal static bool ValidStagger(AuiResolvedStyle style)
            =>!style.Has("stagger")||AuiNum.TryParse(style.Get("stagger"),out var value)&&Finite(value);
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v)&&v>=0&&v<=10;
        static void Error(AuiCompileResult r,AuiNode n,string message)=>r.Diagnostics.Error("DUI026",message,n.Line,n.Column,n.Tag.Length+1);
        public static void Validate(AuiCompileResult r)
        {
            foreach(var n in r.Doc.Nodes)
            {
                var s=r.Styles[n.Index];if(s==null||!Uses(n,s))continue;
                bool overlay=n.Tag=="modal"||n.Tag=="page";
                if(s.Has("motion-scale-factor")||s.Has("motion-scale-origin")||s.Has("motion-slide-x")||s.Has("motion-slide-y"))
                {
                    bool parsed=Read(s.Get("enter"),out var incoming,overlay)&Read(s.Get("exit"),out var outgoing,overlay);
                    int channels=EffectIndex(incoming.Property)|EffectIndex(outgoing.Property);
                    if(s.Has("motion-scale-origin")&&(!parsed||!overlay||(channels&1)==0||Origin(s)<0))
                        Error(r,n,"motion-scale-origin requires a named origin and a page/modal scale effect; flow child positions remain layout-owned.");
                    foreach(var key in new[]{"motion-scale-factor","motion-slide-x","motion-slide-y"})
                    {
                        if(!s.Has(key))continue;
                        bool scale=key=="motion-scale-factor";
                        float min=scale?.1f:-2048f,max=scale?2f:2048f;
                        if(!AuiNum.TryParse(s.Get(key),out var value)||!(value>=min&&value<=max))
                            Error(r,n,key+" is outside its supported numeric range.");
                        if(!parsed||(!scale&&!overlay)||(channels&(scale?1:2))==0)
                            Error(r,n,key+" requires an enter or exit effect that uses its channel; slide offsets are page/modal-only.");
                    }
                }
                // Modal and page root effects belong to their own presentation schedules.
                if(overlay)continue;
                bool valid=Read(s.Get("enter"),out var enter)&Read(s.Get("exit"),out var exit);
                if(!valid)Error(r,n,"enter/exit: fade or fade-scale <16ms–10s> linear, quad, cubic, quart or sine easing, or none.");
                foreach(var key in new[]{"stagger","enter-delay","exit-delay"})if(s.Has(key)&&(!AuiNum.TryParse(s.Get(key),out var v)||!Finite(v)))Error(r,n,key+" takes seconds between 0 and 10.");
                if(s.Has("stagger")&&!NativeAuthoring.Container(n))Error(r,n,"stagger requires a container; it spaces its directly animated children.");
                if(n.HasAttribute("motion-action")&&(n.Tag!="button"||n.Get("motion-action")!="exit"||Scope(n)!=null))Error(r,n,"motion-action=exit is supported only on view lifecycle buttons outside modal and page scopes.");
                if(s.Has("enter-delay")&&enter.Property==null||s.Has("exit-delay")&&exit.Property==null)Error(r,n,"A delay requires the corresponding enter or exit effect.");
                if(enter.Property!=null||exit.Property!=null)
                {
                    if(n.Tag=="spacer"||s.IsDisplayNone||NativeAuthoring.Flag(n,"hidden")||n.HasAttribute("keep"))Error(r,n,"Lifecycle target must be visible, visual and source-owned.");
                    if(NativeMotion.Properties(s).Contains("opacity")||((enter.Property=="fade-scale"||exit.Property=="fade-scale")&&NativeMotion.Properties(s).Contains("scale")))Error(r,n,"Lifecycle and button-state animation cannot write the same opacity or scale. Animate a separate child/parent.");
                }
            }
            var tracks=Build(r).ToArray();
            foreach(var scope in r.Doc.Nodes.Where(n=>n.Tag=="modal"||n.Tag=="page").Concat(new AuiNode[]{null}))
            {
                var local=scope==null?tracks:Build(r,scope).ToArray();
                if(local.Length>256||local.Any(t=>t.EnterDelay+t.Enter.Duration>60||t.ExitDelay+t.Exit.Duration>60))Error(r,scope??r.Doc.Root,"Each lifecycle scope supports at most 256 targets and 60 seconds per direction.");
            }
            if(r.Doc.Nodes.Any(n=>n.HasAttribute("motion-action"))&&!tracks.Any(t=>t.HasExit))Error(r,r.Doc.Root,"An exit button requires at least one exit effect.");
        }
        public static IEnumerable<Track> Build(AuiCompileResult r,AuiNode scope=null)
        {
            foreach(var n in r.Doc.Nodes)
            {
                var s=r.Styles[n.Index]; if(s==null||n.Tag=="modal"||n.Tag=="page"||Scope(n)!=scope)continue;
                if(!Read(s.Get("enter"),out var enter)||!Read(s.Get("exit"),out var exit))continue;
                if(enter.Property==null&&exit.Property==null)continue;
                float ed=s.Number("enter-delay",0), xd=s.Number("exit-delay",0);
                if(n.Parent!=null)
                {
                    var parent=r.Styles[n.Parent.Index];float stagger=parent==null?0:parent.Number("stagger",0);
                    foreach(var child in n.Parent.Children)
                    {
                        if(child==n)break;
                        if(child.Tag=="modal"||child.Tag=="page")continue;
                        var cs=r.Styles[child.Index];if(cs==null)continue;
                        if(Read(cs.Get("enter"),out var ce)&&ce.Property!=null)ed+=stagger;
                        if(Read(cs.Get("exit"),out var cx)&&cx.Property!=null)xd+=stagger;
                    }
                }
                yield return new Track{Node=n,Enter=enter,Exit=exit,EnterDelay=ed,ExitDelay=xd};
            }
        }
        // Shared presentation effect bits; the modal and page adapters use the same values.
        public static int EffectIndex(string name)=>name=="fade-scale"?1:name=="fade-slide"?2:name=="fade-scale-slide"?3:0;
        // Monotone easing keeps alpha inside its authored range. IDs match the
        // original AUI ease table, preserving the original four serialized IDs.
        private static bool SupportedEase(string name)
        {
            int index=AuiSchema.IndexOf(AuiSchema.Eases,name);
            return index>=0&&index<=12;
        }
        public static int EaseIndex(string name)=>SupportedEase(name)?AuiSchema.IndexOf(AuiSchema.Eases,name):0;
        public static float Evaluate(int ease,float t)
        {
            if(ease>=10&&ease<=12)
            {
                if(ease==10)return 1-(float)Math.Cos(t*Math.PI*.5);
                if(ease==11)return (float)Math.Sin(t*Math.PI*.5);
                return .5f*(1-(float)Math.Cos(t*Math.PI));
            }
            if(ease<1||ease>9)return t;
            int power=2+(ease-1)/3,mode=(ease-1)%3;
            if(mode==0)return (float)Math.Pow(t,power);
            if(mode==1)return 1-(float)Math.Pow(1-t,power);
            return t<.5f?.5f*(float)Math.Pow(2*t,power):1-.5f*(float)Math.Pow(2*(1-t),power);
        }
    }
}
