// SPDX-License-Identifier: MPL-2.0
using System.Collections.Generic;
using System.Linq;

namespace Armagan.AUI.Core
{
    /// <summary>
    /// A tooltip is a decorative AUI panel attached to a control.
    /// Lower its visibility into the existing state cascade; every presentation backend
    /// consumes exactly the same state targets. No new event dispatcher or runtime.
    /// </summary>
    public static class NativeTooltip
    {
        public static bool IsTooltip(AuiNode n)=>n.HasAttribute("tooltip-side");
        public static bool HasContentChildren(AuiNode n)=>n.Children.Any(c=>!IsTooltip(c));
        public static bool RuntimeOwner(AuiNode n)=>n.Tag=="button"||n.Tag=="slider"||n.Tag=="select"||n.Tag=="toggle"||n.Tag=="tab"||n.Tag=="input";
        public static float Gap(AuiNode n)=>AuiNum.TryParse(n.Get("tooltip-gap","6"),out var gap)?gap:6;
        public static float Delay(AuiNode n)=>AuiNum.TryParse(n.Get("tooltip-delay","0"),out var delay)?delay:0;
        public static bool Viewport(AuiNode n)=>n.Get("tooltip-viewport")=="true";
        public static int Side(AuiNode n)=>System.Array.IndexOf(new[]{"below","above","left","right"},n.Get("tooltip-side"));
        public static bool Enhanced(AuiNode n)=>IsTooltip(n)&&(Delay(n)>0||Viewport(n));
        static void Error(AuiCompileResult r,AuiNode n,string text)=>r.Diagnostics.Error("DUI106",text,n.Line,n.Column,n.Tag.Length+1);
        static bool Inside(AuiNode node,AuiNode ancestor)
        {
            for(var p=node.Parent;p!=null;p=p.Parent)if(p==ancestor)return true;
            return false;
        }
        public static void Resolve(AuiCompileResult r,bool baked,bool runtime=false)
        {
            foreach(var n in r.Doc.Nodes)
            {
                if(!IsTooltip(n))
                {
                    if(n.HasAttribute("tooltip-gap")||n.HasAttribute("tooltip-delay")||n.HasAttribute("tooltip-viewport"))Error(r,n,"Tooltip options require tooltip-side.");
                    continue;
                }
                var s=r.Styles[n.Index];
                if(s==null)continue;
                var parent=n.Parent;
                if((baked&&!runtime)||!(n.Tag=="panel"||n.Tag=="div")||parent==null||
                    (runtime?!RuntimeOwner(parent):!NativeMotion.Button(parent)))
                {Error(r,n,runtime?"A runtime tooltip must be a panel or div directly inside a button, slider, select, toggle, tab or input.":"A tooltip must be a panel or div directly inside a native button with animate=true.");continue;}
                if(!new[]{"above","below","left","right"}.Contains(n.Get("tooltip-side")))
                    Error(r,n,"tooltip-side must be above, below, left or right.");
                if(!AuiNum.TryParse(n.Get("tooltip-gap","6"),out var gap)||float.IsNaN(gap)||float.IsInfinity(gap)||gap<0||gap>128)
                    Error(r,n,"tooltip-gap must be between 0 and 128 layout units.");
                if(!AuiNum.TryParse(n.Get("tooltip-delay","0"),out var delay)||float.IsNaN(delay)||float.IsInfinity(delay)||delay<0||delay>5)
                    Error(r,n,"tooltip-delay must be between 0 and 5 seconds.");
                if(n.HasAttribute("tooltip-viewport")&&n.Get("tooltip-viewport")!="true"&&n.Get("tooltip-viewport")!="false")
                    Error(r,n,"tooltip-viewport must be true or false.");
                if(parent.Children.Count(c=>IsTooltip(c))!=1||parent.Children.Last()!=n)
                    Error(r,n,"Use exactly one tooltip as the last child of its control.");
                if((!runtime||parent.Tag=="button")&&!HasContentChildren(parent))
                    Error(r,n,"A composite button tooltip requires visible caption/art before the tooltip.");
                if(runtime&&(parent.Tag=="toggle"||parent.Tag=="tab")&&!HasContentChildren(parent)&&
                    parent.Text==null&&!parent.HasAttribute("key")&&!parent.HasAttribute("icon"))
                    Error(r,n,"A toggle or tab tooltip requires a visible label or icon.");
                if(!NativeAuthoring.Fixed(s.Width)||!NativeAuthoring.Fixed(s.Height)||s.Width.Value<=0||s.Height.Value<=0
                    ||s.IsOutOfFlow||s.Left.IsSet||s.Right.IsSet||s.Top.IsSet||s.Bottom.IsSet
                    ||s.Has("grow")||s.Has("shrink")||NativeAuthoring.HasMargin(s)||s.MinWidth.IsSet||s.MaxWidth.IsSet||s.MinHeight.IsSet||s.MaxHeight.IsSet)
                    Error(r,n,"Tooltip requires fixed positive width and height; placement is owned by tooltip-side.");
                if(s.Has("opacity")||s.HasStateRules||n.HasAttribute("hidden")||n.HasAttribute("keep")||n.HasAttribute("if")||
                    (runtime&&s.Bound.Count>0)||NativeMotion.UsesMotion(n)||NativeLifecycle.Uses(n,s))
                    Error(r,n,"Tooltip visibility and state motion are generated; do not author independent opacity, state rules or lifecycle.");
                for(var a=parent;a!=null;a=a.Parent)
                    if(a.Tag=="scroll"||NativeAuthoring.Flag(a,"clip"))
                        Error(r,n,"Tooltip cannot escape a clipping or scrolling ancestor. Use an unclipped control.");
                foreach(var child in r.Doc.Nodes.Where(c=>Inside(c,n)))
                {
                    var cs=r.Styles[child.Index];
                    if(!new[]{"panel","div","text","image","rawimage","spacer"}.Contains(child.Tag)||NativeMotion.UsesMotion(child)
                        ||cs==null||NativeLifecycle.Uses(child,cs)||cs.HasStateRules||IsTooltip(child)||
                        child.Attributes.Any(a=>a.Name.StartsWith("on",System.StringComparison.Ordinal)))
                        Error(r,child,"Tooltip content must be decorative and cannot own independent motion.");
                }
                // Both native layout and the existing animation bakers now see an out-of-flow
                // state target. The writer supplies the exact relative anchors.
                s.Values["position"]="absolute";
                if(runtime)
                {
                    // The root is out of flow. Its actual relative anchors are
                    // baked by the shared tooltip placement helper.
                    s.Values["left"]="0";
                    s.Values["top"]="0";
                    continue;
                }
                s.Values["opacity"]="0";
                foreach(var state in new[]{"hover","selected"})
                    s.States[state]=new Dictionary<string,string>{{"opacity","1"}};
            }
        }
    }
}
