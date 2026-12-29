// SPDX-License-Identifier: MPL-2.0
using System.Linq;

namespace Armagan.AUI.Core
{
    /// <summary>Editor-only modal presentation. Reuse the upstream modal model,
    /// while restricting native composition to one overlay per view.</summary>
    public static class NativeModal
    {
        public static bool Popup(AuiModalInfo modal)=>modal.Node.Get("modal-presentation")=="popup";
        public static float Duration(AuiModalInfo modal)
            => AuiNum.TryParse(modal.Node.Get("modal-duration","0.18"),out var value)?value:.18f;

        static void Error(AuiCompileResult r,AuiNode n,string message)
            =>r.Diagnostics.Error("DUI105",message,n.Line,n.Column,n.Tag.Length+1);
        static bool Within(AuiNode node,AuiNode ancestor)
        {
            for(var p=node;p!=null;p=p.Parent)if(p==ancestor)return true;
            return false;
        }

        public static void Validate(AuiCompileResult r,bool baked)
        {
            var root=r.Doc.Root;
            if(r.Info.Modals.Count>1)Error(r,root,"Native presentation currently supports one modal per view.");
            foreach(var m in r.Info.Modals)
            {
                var n=m.Node;var s=r.Styles[n.Index];
                if(baked)Error(r,n,"Native modal presentation requires native layout; original runtime modals retain their existing backend.");
                if(n.Parent!=root||s==null)continue;
                string presentation=n.Get("modal-presentation","dialog");
                if(presentation!="dialog"&&presentation!="popup")
                    Error(r,n,"modal-presentation must be dialog or popup.");
                if(!NativeAuthoring.Fixed(s.Width)||!NativeAuthoring.Fixed(s.Height)||s.Width.Value<=0||s.Height.Value<=0)
                    Error(r,n,"An overlay requires a positive fixed width and height.");
                if(Popup(m))
                {
                    if(!s.IsAbsolute&&s.Anchor=="none"||s.Anchor=="fill")
                        Error(r,n,"A popup needs explicit absolute positioning or a non-fill anchor.");
                    if(s.Left.IsSet&&s.Right.IsSet||s.Top.IsSet&&s.Bottom.IsSet)
                        Error(r,n,"A fixed-size popup uses at most one edge per axis.");
                }
                else if(s.Anchor!="center"||s.IsAbsolute||s.Top.IsSet||s.Bottom.IsSet||s.Left.IsSet||s.Right.IsSet)
                    Error(r,n,"Use anchor: center without edge offsets for a dialog.");
                if(s.Has("opacity")||s.IsDisplayNone||n.HasAttribute("hidden")||n.HasAttribute("keep")||n.HasAttribute("show"))
                    Error(r,n,"Modal presentation owns dialog visibility and opacity. Use enabled for initial visibility.");
                if(r.Styles[root.Index].Wrap)Error(r,n,"A modal needs a non-grid view root.");
                if(!AuiNum.TryParse(n.Get("modal-duration","0.18"),out var seconds)||float.IsNaN(seconds)||seconds<.04f||seconds>2f)
                    Error(r,n,"modal-duration is a number of seconds from 0.04 to 2.");
                if(!m.Dismissable&&!r.Doc.Nodes.Any(x=>x.Get("close-modal")==m.Id&&Within(x,n)))
                    Error(r,n,"A non-dismissable modal needs a close-modal button within the dialog.");
                if(!r.Doc.Nodes.Any(x=>x.Get("open-modal")==m.Id&&!Within(x,n)))
                    Error(r,n,"Provide an open-modal button outside the dialog.");
                foreach(var target in r.Doc.Nodes.Where(x=>Within(x,n)))
                    if(NativeLifecycle.Uses(target,r.Styles[target.Index]))
                        Error(r,target,"Modal presentation owns this hierarchy; put lifecycle motion outside the dialog.");
            }
            foreach(var n in r.Doc.Nodes.Where(x=>x.HasAttribute("open-modal")||x.HasAttribute("close-modal")))
            {
                bool open=n.HasAttribute("open-modal"),close=n.HasAttribute("close-modal");
                var m=r.Info.Modals.FirstOrDefault(x=>x.Id==n.Get(open?"open-modal":"close-modal"));
                if(n.Tag!="button"||open==close||m==null||Within(n,m.Node)==open)
                    Error(r,n,"Use one modal action on a button: open-modal outside or close-modal inside its named dialog.");
                if(NativeAuthoring.Flag(n,"disabled")||n.HasAttribute("motion-action"))
                    Error(r,n,"Modal action buttons must be enabled and cannot also control view lifecycle.");
            }
        }
    }
}
