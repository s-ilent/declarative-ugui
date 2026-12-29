// SPDX-License-Identifier: MPL-2.0
using System.Linq;

namespace Armagan.AUI.Core
{
    /// <summary>Editor-only modal presentation. Reuse the upstream modal model,
    /// with sibling overlay surfaces and trigger-derived cascade ancestry.</summary>
    public static class NativeModal
    {
        public const int MaxPopupOpeners=8; // Bounded parameterless event entry points in Udon.
        // An ordered list of native text element IDs, not a new expression language.
        public static string[] TextIds(AuiNode node,string attribute)
            =>(node.Get(attribute)??"").Split(new[]{' ','\t','\r','\n'},System.StringSplitOptions.RemoveEmptyEntries);
        public static bool Popup(AuiModalInfo modal)=>modal.Node.Get("modal-presentation")=="popup";
        public static bool Anchored(AuiModalInfo modal)=>modal.Node.HasAttribute("popup-side");
        // Stable serialized order for both presentation adapters.
        public static int Side(AuiModalInfo modal)=>System.Array.IndexOf(new[]{"below","above","left","right"},modal.Node.Get("popup-side"));
        public static float Gap(AuiModalInfo modal)=>AuiNum.TryParse(modal.Node.Get("popup-gap","6"),out var v)?v:6;
        public static bool FitViewport(AuiModalInfo modal)=>modal.Node.Get("modal-fit")=="viewport";
        public static float Margin(AuiModalInfo modal)=>AuiNum.TryParse(modal.Node.Get("modal-margin","0"),out var v)?v:0;
        public static int Alignment(AuiModalInfo modal)=>modal.Node.Get("popup-align")=="start"?1:modal.Node.Get("popup-align")=="end"?2:0;
        public static bool Flip(AuiModalInfo modal)=>modal.Node.Get("popup-flip","true")!="false";
        public static float Dim(AuiModalInfo modal)=>AuiNum.TryParse(modal.Node.Get("modal-dim"),out var v)?v:Popup(modal)?0:.6f;
        public static bool PlacementOptions(AuiModalInfo modal)=>FitViewport(modal)||modal.Node.HasAttribute("modal-margin")||modal.Node.HasAttribute("popup-align")||modal.Node.HasAttribute("popup-flip");
        static bool Range(string value,float min,float max)=>AuiNum.TryParse(value,out var v)&&!float.IsNaN(v)&&!float.IsInfinity(v)&&v>=min&&v<=max;
        public static float Duration(AuiModalInfo modal)
            => AuiNum.TryParse(modal.Node.Get("modal-duration","0.18"),out var value)?value:.18f;

        // Shared style grammar; omitted directions keep the legacy duration and linear fade.
        // Effect bits: 0 fade, 1 scale, 2 slide, 3 scale and slide. A zero duration means none.
        public static void Motion(AuiModalInfo modal,AuiResolvedStyle style,bool enter,out float seconds,out int effect,out int ease)
        {
            seconds=Duration(modal);effect=0;ease=0;
            string key=enter?"enter":"exit";
            if(!style.Has(key))return;
            if(!NativeLifecycle.Read(style.Get(key),out var transition,true))return;
            if(transition.Property==null){seconds=0;return;}
            seconds=transition.Duration;
            effect=transition.Property=="fade-scale"?1:transition.Property=="fade-slide"?2:transition.Property=="fade-scale-slide"?3:0;
            ease=NativeLifecycle.EaseIndex(transition.Ease);
        }

        static void Error(AuiCompileResult r,AuiNode n,string message)
            =>r.Diagnostics.Error("DUI105",message,n.Line,n.Column,n.Tag.Length+1);
        static bool Within(AuiNode node,AuiNode ancestor)
        {
            for(var p=node;p!=null;p=p.Parent)if(p==ancestor)return true;
            return false;
        }

        // A focus hint is a normal element reference. It never creates a new control.
        public static AuiNode InitialFocus(AuiCompileResult r,AuiNode scope)
            =>scope.HasAttribute("initial-focus")?r.Doc.FindById(scope.Get("initial-focus")):null;
        public static bool ValidInitialFocus(AuiCompileResult r,AuiNode scope)
        {
            if(!scope.HasAttribute("initial-focus"))return true;
            var target=InitialFocus(r,scope);
            if(target==null||!Within(target,scope)||
                !new[]{"button","toggle","slider","input","select","tab"}.Contains(target.Tag)||
                NativeAuthoring.Flag(target,"disabled"))return false;
            for(var n=target;n!=scope;n=n.Parent)
                if(NativeAuthoring.Flag(n,"hidden")||r.Styles[n.Index]?.IsDisplayNone==true)return false;
            return true;
        }

        public static AuiModalInfo Parent(AuiCompileResult r,AuiModalInfo modal)
        {
            var opener=r.Doc.Nodes.FirstOrDefault(x=>x.Get("open-modal")==modal.Id&&!Within(x,modal.Node));
            return opener==null?null:r.Info.Modals.FirstOrDefault(x=>Within(opener,x.Node));
        }

        public static void Validate(AuiCompileResult r,bool baked)
        {
            var root=r.Doc.Root;
            bool cascade=r.Info.Modals.Count>1;
            if(r.Info.Modals.Count>32)Error(r,root,"Native presentation supports up to 32 overlays per view.");
            if(cascade)
            {
                foreach(var m in r.Info.Modals)
                {
                    var openers=r.Doc.Nodes.Where(x=>x.Get("open-modal")==m.Id&&!Within(x,m.Node)).ToArray();
                    // Shared overlays may have several triggers in the same owning branch.
                    var parents=openers.Select(opener=>r.Info.Modals.FirstOrDefault(x=>Within(opener,x.Node))).Distinct().ToArray();
                    if(parents.Length>1)Error(r,m.Node,"An overlay cannot be opened from different modal branches.");

                    if(m.StartOpen)Error(r,m.Node,"Multiple overlays must start closed (enabled=false).");
                    if(Parent(r,m)!=null&&(!Popup(m)||!Anchored(m)))
                        Error(r,m.Node,"A submenu requires modal-presentation=popup and popup-side.");
                    var visited=new System.Collections.Generic.HashSet<AuiModalInfo>();
                    for(var ancestor=m;ancestor!=null;ancestor=Parent(r,ancestor))
                        if(!visited.Add(ancestor)){Error(r,m.Node,"Cyclic overlay opening chain.");break;}
                }
            }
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
                if(n.HasAttribute("modal-fit")&&n.Get("modal-fit")!="fixed"&&!FitViewport(m))
                    Error(r,n,"modal-fit must be fixed or viewport.");
                if(FitViewport(m)&&Popup(m)&&!Anchored(m))
                    Error(r,n,"Viewport fitting requires a centered dialog or trigger-relative popup.");
                if(FitViewport(m)&&(s.MinWidth.IsSet||s.MinHeight.IsSet||s.MaxWidth.IsSet||s.MaxHeight.IsSet||s.Has("grow")||s.Has("shrink")))
                    Error(r,n,"Viewport fitting owns size constraints; provide preferred fixed width and height.");
                if(n.HasAttribute("modal-margin")&&(!FitViewport(m)&&!Anchored(m)||!Range(n.Get("modal-margin"),0,128)))
                    Error(r,n,"modal-margin requires viewport fitting or a trigger-relative popup and a number from 0 to 128.");
                if(n.HasAttribute("popup-align")&&(!Anchored(m)||!new[]{"center","start","end"}.Contains(n.Get("popup-align"))))
                    Error(r,n,"popup-align requires popup-side and center, start or end.");
                if(n.HasAttribute("popup-flip")&&(!Anchored(m)||!new[]{"true","false"}.Contains(n.Get("popup-flip"))))
                    Error(r,n,"popup-flip requires popup-side and true or false.");
                if(n.HasAttribute("modal-dim")&&!Range(n.Get("modal-dim"),0,1))
                    Error(r,n,"modal-dim must be a number from 0 to 1.");
                if(!ValidInitialFocus(r,n))
                    Error(r,n,"initial-focus must name an enabled visible control within this overlay.");
                if(n.HasAttribute("modal-text-to"))
                {
                    var targets=TextIds(n,"modal-text-to");
                    var openers=r.Doc.Nodes.Where(x=>x.Get("open-modal")==m.Id&&!Within(x,n)).ToArray();
                    if(targets.Length<1||targets.Length>8||targets.Distinct().Count()!=targets.Length)
                        Error(r,n,"modal-text-to requires one to eight distinct text IDs.");
                    if(m.StartOpen||openers.Length<1||openers.Length>MaxPopupOpeners)
                        Error(r,n,"A contextual text overlay must start closed and have one to eight openers.");
                    foreach(var id in targets)
                    {
                        var target=r.Doc.FindById(id);
                        if(target==null||target.Tag!="text"||!Within(target,n)||NativeAuthoring.Flag(target,"rich")||
                           target.HasAttribute("keep"))
                            Error(r,n,"modal-text-to must name plain, unpreserved text inside the target overlay: "+id);
                    }
                    foreach(var opener in openers)
                    {
                        var sources=TextIds(opener,"modal-text-from");
                        if(sources.Length!=targets.Length)Error(r,opener,"modal-text-from must provide one source per modal-text-to target.");
                        foreach(var id in sources)
                        {
                            var source=r.Doc.FindById(id);
                            if(source==null||source.Tag!="text"||Within(source,n)||NativeAuthoring.Flag(source,"rich"))
                                Error(r,opener,"modal-text-from must name plain text outside the target overlay: "+id);
                        }
                    }
                }
                if(n.HasAttribute("popup-gap")&&!Anchored(m))
                    Error(r,n,"popup-gap requires popup-side.");
                if(Anchored(m))
                {
                    if(!Popup(m)||Side(m)<0)
                        Error(r,n,"popup-side requires modal-presentation=popup and below, above, left or right.");
                    if(!AuiNum.TryParse(n.Get("popup-gap","6"),out var gap)||float.IsNaN(gap)||float.IsInfinity(gap)||gap<0||gap>128)
                        Error(r,n,"popup-gap must be a number between 0 and 128.");
                    if(m.StartOpen)Error(r,n,"An anchored popup must start closed (enabled=false).");
                    if(s.IsAbsolute||s.Anchor!="none"||s.Left.IsSet||s.Right.IsSet||s.Top.IsSet||s.Bottom.IsSet||s.Has("grow")||s.Has("shrink")||s.MinWidth.IsSet||s.MaxWidth.IsSet||s.MinHeight.IsSet||s.MaxHeight.IsSet)
                        Error(r,n,"Anchored popup owns placement; specify only fixed width and height, not anchor, position, edges or flex constraints.");
                    var openers=r.Doc.Nodes.Where(x=>x.Get("open-modal")==m.Id&&!Within(x,n)).ToArray();
                    if(openers.Length<1||openers.Length>MaxPopupOpeners)
                        Error(r,n,"An anchored popup needs one to "+MaxPopupOpeners+" open-modal buttons in the same branch.");
                    // Use the existing native overlay path, not a second layout engine.
                    s.Values["anchor"]="center";
                }
                else if(Popup(m))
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
                foreach(var key in new[]{"enter","exit"})
                    if(s.Has(key)&&!NativeLifecycle.Read(s.Get(key),out _,true))
                        Error(r,n,key+" on a modal accepts fade, fade-scale, fade-slide or fade-scale-slide <16ms–10s> linear/in-quad/out-quad/in-out-quad, or none.");
                if(s.Has("stagger")||s.Has("enter-delay")||s.Has("exit-delay")||n.HasAttribute("motion-action"))
                    Error(r,n,"Modal effects are immediate on accepted requests; delays, stagger and view lifecycle actions are not supported on modal roots.");
                if(NativeMotion.Properties(s).Contains("opacity")||NativeMotion.Properties(s).Contains("scale"))
                    Error(r,n,"Modal presentation owns opacity and scale; animate state changes on a child instead.");
                foreach(var target in r.Doc.Nodes.Where(x=>x!=n&&Within(x,n)))
                    if(NativeLifecycle.Uses(target,r.Styles[target.Index]))
                        Error(r,target,"Modal presentation owns this hierarchy; put lifecycle motion on the modal root or outside the dialog.");
            }
            foreach(var n in r.Doc.Nodes.Where(x=>x.HasAttribute("modal-text-from")))
            {
                var m=r.Info.Modals.FirstOrDefault(x=>x.Id==n.Get("open-modal"));
                if(n.Tag!="button"||m==null||!m.Node.HasAttribute("modal-text-to"))
                    Error(r,n,"modal-text-from requires an open-modal action targeting modal-text-to.");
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
