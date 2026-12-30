// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;

namespace Armagan.AUI.Core
{
    /// <summary>Constraints of the editor-only page presentation profile.
    /// The upstream analyzer owns group membership, default page and tab references.</summary>
    public static class NativePageGroups
    {
        public static float Duration(AuiPageGroup group)
        {
            return AuiNum.TryParse(group.Node.Get("page-duration","0.24"),out var value)?value:.24f;
        }
        // Preserve legacy total page-duration: sequential defaults to half per direction,
        // crossfade defaults to the full duration. Explicit page effects override only their direction.
        public static void Motion(AuiPageGroup group,AuiResolvedStyle style,bool enter,out float seconds,out int effect,out int ease)
        {
            seconds=Duration(group)*(group.Mode=="sequential"?.5f:1f);effect=0;ease=0;
            if(NativeLifecycle.Reduced(group.Node)){seconds=0;return;}
            string key=enter?"enter":"exit";
            if(!style.Has(key)||!NativeLifecycle.Read(style.Get(key),out var transition,true)||transition.Property==null)return;
            seconds=transition.Duration;effect=NativeLifecycle.EffectIndex(transition.Property);ease=NativeLifecycle.EaseIndex(transition.Ease);
        }

        static void Error(AuiCompileResult r,AuiNode n,string message)
            =>r.Diagnostics.Error("DUI104",message,n.Line,n.Column,n.Tag.Length+1);
        static bool Within(AuiNode n,AuiNode host)
        {
            for(var p=n;p!=null;p=p.Parent)if(p==host)return true;
            return false;
        }
        // A nested group is owned by the page branch containing its host, never by
        // the outer group's navigation strip. Ordered nearest to farthest.
        public static IEnumerable<AuiNode> AncestorPages(AuiNode node)
        {
            for(var parent=node.Parent;parent!=null;parent=parent.Parent)
                if(parent.Tag=="page")yield return parent;
        }
        public static AuiNode Selector(AuiCompileResult r,AuiPageGroup group)
        {
            var id=group.Node.Get("page-select");
            return id==null?null:r.Doc.Nodes.FirstOrDefault(x=>x.Tag=="select"&&x.Id==id);
        }
        // Optional named panel replaces the tab strip, using the same page-owned
        // selection and input gates. Page-local links do not participate in its selected skin.
        public static AuiNode Menu(AuiCompileResult r,AuiPageGroup group)
        {
            var id=group.Node.Get("page-nav");
            return id==null?null:r.Doc.FindById(id);
        }
        public static IEnumerable<AuiNode> Links(AuiCompileResult r,AuiPageGroup group)
            =>r.Doc.Nodes.Where(n=>n.Tag=="button"&&n.HasAttribute("page-link")&&group.IndexOfPage(n.Get("page-link"))>=0);
        public static bool IsPrimaryLink(AuiCompileResult r,AuiNode node)
            =>node.Tag=="button"&&node.HasAttribute("page-link")&&r.Info.PageGroups.Any(g=>
                g.IndexOfPage(node.Get("page-link"))>=0&&Menu(r,g)!=null&&Within(node,Menu(r,g)));
        // Bounded per-group visit list, including the current page. Zero is opt-out.
        public static int HistoryCapacity(AuiPageGroup group)
            =>int.TryParse(group.Node.Get("page-history"),out var n)&&n>=2&&n<=64?n:0;
        public static IEnumerable<AuiNode> HistoryButtons(AuiCompileResult r,AuiPageGroup group,bool forward)
            =>r.Doc.Nodes.Where(n=>n.Tag=="button"&&n.Get(forward?"page-forward":"page-back")==group.Id);
        public static void Validate(AuiCompileResult r,bool baked)
        {
            var hosts=new HashSet<AuiNode>();
            var allHosts=new HashSet<AuiNode>(r.Info.PageGroups.Select(g=>g.Node.Parent).Where(p=>p!=null));
            foreach(var group in r.Info.PageGroups)
            {
                var n=group.Node;
                var host=n.Parent;
                if(n.HasAttribute("page-history")&&HistoryCapacity(group)==0)
                    Error(r,n,"page-history must be an integer visit capacity from 2 to 64.");
                if(baked)Error(r,n,"Editor-only page groups require native layout. The original AUI runtime retains its baked pages.");
                var selector=Selector(r,group);
                bool dropdown=n.HasAttribute("page-select"),menuMode=n.HasAttribute("page-nav");
                var menu=Menu(r,group);
                var navigation=dropdown?selector:menuMode?menu:group.Tabs;
                int sources=(dropdown?1:0)+(menuMode?1:0)+(group.Tabs!=null?1:0);
                if(host==null || (host.Tag!="panel"&&host.Tag!="div") || navigation==null || navigation.Parent!=host ||
                    sources!=1||(menuMode&&menu.Tag!="panel"&&menu.Tag!="div"))
                {Error(r,n,"Put pages and exactly one tabs strip, named page-select or named page-nav panel/div directly inside the same host panel or div.");continue;}
                if(dropdown)
                {
                    if(selector.Children.Count!=group.Pages.Count||!selector.Children.Select(o=>o.Get("value")).SequenceEqual(group.Pages.Select(page=>page.Id)))
                        Error(r,n,"page-select options must name every page ID in page order using value.");
                    if(!int.TryParse(selector.Get("value","0"),out var initial)||initial!=group.DefaultIndex)
                        Error(r,selector,"page-select initial index must match the pages default.");
                    if(NativeAuthoring.Flag(selector,"disabled"))Error(r,selector,"A page-select must be enabled.");
                }
                if(!hosts.Add(host))Error(r,n,"Each page group needs a separate host panel.");
                if(group.Pages.Count<2||group.Pages.Count>8)Error(r,n,"Native page groups support two to eight pages.");
                if(menuMode)
                {
                    var primary=Links(r,group).Where(link=>Within(link,menu)).ToArray();
                    if(primary.Length!=group.Pages.Count||primary.Select(link=>link.Get("page-link")).Distinct().Count()!=group.Pages.Count)
                        Error(r,menu,"Provide exactly one primary page-link button for each page in the page-nav panel.");
                }
                else if(!dropdown&&(group.TabNodes.Count!=group.Pages.Count||group.TabNodes.Select(t=>t.Get("page")).Distinct().Count()!=group.Pages.Count))
                    Error(r,n,"Provide exactly one tab for each page.");
                if(!AuiNum.TryParse(n.Get("page-duration","0.24"),out var seconds)||float.IsNaN(seconds)||seconds<.04f||seconds>2f)
                    Error(r,n,"page-duration is a number of seconds from 0.04 to 2.");
                var s=r.Styles[n.Index];
                var parent=r.Styles[host.Index];
                // No intrinsic layout from the inactive pages. The viewport owns its size.
                bool width=NativeAuthoring.Fixed(s.Width)||(parent.IsRow?s.Grow>0:parent.Align=="stretch");
                bool height=NativeAuthoring.Fixed(s.Height)||(parent.IsRow?parent.Align=="stretch":s.Grow>0);
                if(!width||!height||s.IsAbsolute||s.Anchor!="none"||parent.Wrap)
                    Error(r,n,"Pages need a sized flow viewport: fixed dimensions or parent stretch/grow, not overlay or grid placement.");
                if(s.Wrap||s.IsRow||s.Has("gap")||s.Has("justify")||s.Has("align"))
                    Error(r,n,"The pages viewport overlaps its pages; put flow properties on each page instead.");
                foreach(var page in group.Pages)
                {
                    if(!NativeModal.ValidInitialFocus(r,page))
                        Error(r,page,"initial-focus must name an enabled visible control within this page.");
                    var ps=r.Styles[page.Index];
                    foreach(var key in new[]{"enter","exit"})
                    {
                        if(!ps.Has(key))continue;
                        if(!NativeLifecycle.Read(ps.Get(key),out var transition,true)||transition.Property==null)
                            Error(r,page,"Page "+key+" requires fade, fade-scale, fade-slide or fade-scale-slide with a positive lifecycle duration and supported easing.");
                        else if((NativeLifecycle.EffectIndex(transition.Property)&2)!=0&&!NativeAuthoring.Flag(n,"clip"))
                            Error(r,page,"Page slide motion requires clip=true on the pages viewport.");
                    }
                    if(!NativeLifecycle.ValidStagger(ps)||ps.Has("enter-delay")||ps.Has("exit-delay")||page.HasAttribute("motion-action"))
                        Error(r,page,"Page root delays and view lifecycle actions are unsupported; stagger must be 0 to 10 seconds.");
                    if(NativeMotion.Properties(ps).Contains("opacity")||NativeMotion.Properties(ps).Contains("scale"))
                        Error(r,page,"Page transitions own root opacity and scale; animate state changes on a child instead.");
                    if(new[]{"width","height","min-width","min-height","max-width","max-height","grow","shrink","position","anchor","left","right","top","bottom"}.Any(ps.Has))
                        Error(r,page,"A page fills the pages viewport. Style its own content layout, not its outer geometry.");
                }
                foreach(var target in group.Pages.Concat(group.TabNodes).Concat(new[]{n,navigation,host}))
                {
                    var ts=r.Styles[target.Index];
                    if(NativeAuthoring.Flag(target,"hidden")||ts.IsDisplayNone||target.HasAttribute("keep"))
                        Error(r,target,"Page navigation owns the visibility and layout of this element.");
                    if((target.Tag=="page"||target==navigation) && ts.Has("opacity"))
                        Error(r,target,"Page navigation owns this CanvasGroup opacity. Apply opacity to a child instead.");
                }
                foreach(var target in r.Doc.Nodes.Where(x=>Within(x,host)))
                {
                    // A nested host validates its own subtree. The outer schedule may
                    // animate the host as a whole, but must not claim inner page tracks.
                    if(allHosts.Any(other=>other!=host&&Within(other,host)&&Within(target,other)))continue;
                    if(!group.Pages.Contains(target)&&!group.Pages.Contains(NativeLifecycle.Scope(target))&&NativeLifecycle.Uses(target,r.Styles[target.Index]))
                        Error(r,target,"Place lifecycle motion outside the page-group host; page transitions own the host hierarchy.");
                }
            }
            foreach(var link in r.Doc.Nodes.Where(x=>x.HasAttribute("page-link")))
            {
                var target=r.Info.PageGroups.FirstOrDefault(g=>g.IndexOfPage(link.Get("page-link"))>=0);
                if(link.Tag!="button"||target==null)
                {Error(r,link,"page-link must name a page ID on a native button.");continue;}
                var menu=Menu(r,target);
                bool primary=menu!=null&&Within(link,menu);
                var scope=AncestorPages(link).FirstOrDefault();
                // A secondary link belongs to a direct page of the same group, never
                // an inner group or a different page branch.
                if(!primary&&!target.Pages.Contains(scope)||
                    allHosts.Any(host=>host!=target.Node.Parent&&Within(host,target.Node.Parent)&&Within(link,host)))
                    Error(r,link,"A page-link must be inside its target group's page-nav panel or one of its own pages.");
                if(NativeAuthoring.Flag(link,"disabled")||NativeAuthoring.Flag(link,"hidden")||
                    r.Styles[link.Index].IsDisplayNone||link.HasAttribute("keep")||link.HasAttribute("open-modal")||
                    link.HasAttribute("close-modal")||link.HasAttribute("motion-action"))
                    Error(r,link,"A page-link button must be visible, enabled, source-owned and have no competing presentation action.");
                for(var ancestor=link.Parent;ancestor!=null&&ancestor!=target.Node.Parent;ancestor=ancestor.Parent)
                    if(NativeAuthoring.Flag(ancestor,"hidden")||r.Styles[ancestor.Index].IsDisplayNone)
                    {Error(r,link,"A page-link cannot be hidden by its authored container.");break;}
                if(primary&&NativeMotion.Button(link))
                    Error(r,link,"Primary page-link buttons use native Selectable tint/sprite states; animate separate page contents instead.");
            }
            foreach(var button in r.Doc.Nodes.Where(n=>n.HasAttribute("page-back")||n.HasAttribute("page-forward")))
            {
                bool back=button.HasAttribute("page-back"),forward=button.HasAttribute("page-forward");
                var id=button.Get(back?"page-back":"page-forward");
                var group=r.Info.PageGroups.FirstOrDefault(g=>g.Id==id);
                if(button.Tag!="button"||back&&forward||group==null||HistoryCapacity(group)==0)
                {Error(r,button,"Use one page-back or page-forward action naming a page-history group on a native button.");continue;}
                var host=group.Node.Parent;
                if(host==null||!Within(button,host)||allHosts.Any(other=>other!=host&&Within(other,host)&&Within(button,other)))
                    Error(r,button,"A history button must be within its own group host, not a nested or unrelated group.");
                if(NativeAuthoring.Flag(button,"disabled")||NativeAuthoring.Flag(button,"hidden")||
                    r.Styles[button.Index].IsDisplayNone||button.HasAttribute("keep")||button.HasAttribute("page-link")||
                    button.HasAttribute("open-modal")||button.HasAttribute("close-modal")||button.HasAttribute("motion-action"))
                    Error(r,button,"History owns button availability; use an enabled source-owned button with no competing action.");
            }
            foreach(var group in r.Info.PageGroups)
            {
                var host=group.Node.Parent;
                if(host==null)continue;
                for(var parent=host.Parent;parent!=null;parent=parent.Parent)
                {
                    if(!hosts.Contains(parent))continue;
                    var enclosing=r.Info.PageGroups.First(g=>g.Node.Parent==parent);
                    if(!enclosing.Pages.Any(page=>Within(host,page)))
                        Error(r,host,"Nest a page-group host inside a page of the enclosing group, not its navigation or parallel content.");
                    break;
                }
            }
        }
    }
}
