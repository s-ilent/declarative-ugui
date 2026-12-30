// SPDX-License-Identifier: MPL-2.0
using System.Linq;
using System.Collections.Generic;

namespace Armagan.AUI.Core
{
    /// <summary>Reusable, non-modal, initially hidden notification panels.</summary>
    public static class NativeNotice
    {
        public static IEnumerable<AuiNode> Notices(AuiCompileResult r)
            =>r.Doc.Nodes.Where(n=>n.Get("notice")=="true");
        public static IEnumerable<AuiNode> Buttons(AuiCompileResult r,AuiNode notice,bool show)
            =>r.Doc.Nodes.Where(n=>n.Tag=="button"&&n.HasAttribute(show?"show-notice":"hide-notice")&&n.Get(show?"show-notice":"hide-notice")==notice.Id);
        public static float Seconds(AuiNode n,string key)
            =>AuiNum.TryParse(n.Get(key,"0"),out var value)?value:0;
        static bool Within(AuiNode n,AuiNode root)
        {
            for(var p=n;p!=null;p=p.Parent)if(p==root)return true;
            return false;
        }
        static bool ValidTime(AuiNode n,string key,float max)
            =>AuiNum.TryParse(n.Get(key,"0"),out var t)&&!float.IsNaN(t)&&!float.IsInfinity(t)&&t>=0&&t<=max&&(t==0||t>=.016f);
        static void Error(AuiCompileResult r,AuiNode n,string message)
            =>r.Diagnostics.Error("DUI106",message,n.Line,n.Column,n.Tag.Length+1);
        public static void Validate(AuiCompileResult r,bool baked)
        {
            var notices=Notices(r).ToArray();
            foreach(var n in r.Doc.Nodes.Where(n=>n.HasAttribute("notice")||n.HasAttribute("notice-timeout")||n.HasAttribute("notice-duration")))
            {
                if(baked||string.IsNullOrEmpty(n.Id)||n.Get("notice")!="true"||(n.Tag!="panel"&&n.Tag!="div")||n.Parent==null)
                {Error(r,n,"Notifications require notice=true on a native panel/div.");continue;}
                var s=r.Styles[n.Index];var ps=r.Styles[n.Parent.Index];
                // A normal flow child can disappear without leaving a generated slot.
                // Place the stack itself in an anchored panel for corner toasts.
                if((n.Parent.Tag!="panel"&&n.Parent.Tag!="div")||ps.IsRow||ps.Wrap||ps.Justify!="start"||
                    NativeAuthoring.PercentFlowHost(r,n.Parent)||!NativeAuthoring.SpaceBetweenItem(n,s)||
                    NativeAuthoring.NeedsFlowSlot(s)||s.Grow!=0||NativeAuthoring.Flag(n,"hidden")||s.IsDisplayNone||
                    n.HasAttribute("keep")||NativeTooltip.IsTooltip(n))
                    Error(r,n,"Put each notice in a vertical start-aligned panel/div with ordinary flow sizing and no margins, grow, hidden or keep.");
                if(!ValidTime(n,"notice-timeout",120)||!ValidTime(n,"notice-duration",2))
                    Error(r,n,"notice-timeout accepts 0 (manual) or 0.016–120 seconds; notice-duration accepts 0 (instant) or 0.016–2 seconds.");
                if(notices.Any(other=>other!=n&&Within(other,n))||NativeDisclosure.Headers(r).Any(h=>NativeDisclosure.Body(r,h)==n)||
                    r.Doc.Nodes.Any(child=>Within(child,n)&&(NativeLifecycle.Uses(child,r.Styles[child.Index])||
                        child.Tag=="modal"||child.Tag=="pages"||child.HasAttribute("disclosure"))))
                    Error(r,n,"A notice owns its visibility and fade. Do not nest notices, disclosure, page groups, modals or independent lifecycle motion inside it.");
                if(!Buttons(r,n,true).Any())Error(r,n,"Provide at least one external show-notice button.");
                if(Seconds(n,"notice-timeout")==0&&!Buttons(r,n,false).Any())
                    Error(r,n,"A manually dismissed notice needs a hide-notice button.");
            }
            foreach(var n in r.Doc.Nodes.Where(n=>n.HasAttribute("show-notice")||n.HasAttribute("hide-notice")))
            {
                bool show=n.HasAttribute("show-notice"),hide=n.HasAttribute("hide-notice");
                var target=notices.FirstOrDefault(x=>x.Id==n.Get(show?"show-notice":"hide-notice"));
                if(n.Tag!="button"||show&&hide||target==null)
                {Error(r,n,"Use one show-notice or hide-notice action naming a notice panel ID on a button.");continue;}
                if(NativeLifecycle.Scope(n)!=NativeLifecycle.Scope(target)||show&&Within(n,target)||
                    NativeAuthoring.Flag(n,"hidden")||NativeAuthoring.Flag(n,"disabled")||r.Styles[n.Index].IsDisplayNone||
                    n.HasAttribute("keep")||new[]{"open-modal","close-modal","page-link","page-back","page-forward","motion-action"}.Any(n.HasAttribute))
                    Error(r,n,"Notice buttons must be enabled, source-owned, in the same page/modal scope and have no competing presentation action. A show button must be outside its notice.");
            }
        }
    }
}
