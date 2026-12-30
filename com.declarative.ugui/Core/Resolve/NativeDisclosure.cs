// SPDX-License-Identifier: MPL-2.0
using System.Linq;
using System.Collections.Generic;

namespace Armagan.AUI.Core
{
    /// <summary>Native flow disclosure: a Toggle owns a sibling panel's visibility.</summary>
    public static class NativeDisclosure
    {
        public static IEnumerable<AuiNode> Headers(AuiCompileResult r)
            =>r.Doc.Nodes.Where(n=>n.Tag=="toggle"&&n.HasAttribute("disclosure"));
        public static AuiNode Body(AuiCompileResult r,AuiNode header)
            =>r.Doc.FindById(header.Get("disclosure"));
        public static AuiNode Group(AuiCompileResult r,AuiNode header)
            =>header.HasAttribute("disclosure-group")?r.Doc.FindById(header.Get("disclosure-group")):null;
        public static float Duration(AuiNode header)
            =>AuiNum.TryParse(header.Get("disclosure-duration","0"),out var time)?time:0;
        static void Error(AuiCompileResult r,AuiNode n,string message)
            =>r.Diagnostics.Error("DUI105",message,n.Line,n.Column,n.Tag.Length+1);
        public static void Validate(AuiCompileResult r,bool baked)
        {
            var bodies=new HashSet<AuiNode>();
            var groups=new Dictionary<AuiNode,int>();
            foreach(var n in r.Doc.Nodes.Where(n=>n.HasAttribute("disclosure")||n.HasAttribute("disclosure-group")||n.HasAttribute("disclosure-duration")))
            {
                if(baked||n.Tag!="toggle"||!n.HasAttribute("disclosure"))
                {Error(r,n,"Disclosure requires a native toggle with a disclosure body ID.");continue;}
                var body=Body(r,n);var parent=n.Parent;
                if(body==null||parent==null||body.Parent!=parent||(body.Tag!="panel"&&body.Tag!="div")||
                    (parent.Tag!="panel"&&parent.Tag!="div")||parent.Children.IndexOf(body)!=parent.Children.IndexOf(n)+1)
                {Error(r,n,"Put the disclosure toggle immediately before its sibling body panel/div inside a section panel/div.");continue;}
                if(!bodies.Add(body))Error(r,n,"A disclosure body must have exactly one owning toggle.");
                var s=r.Styles[body.Index];var ps=r.Styles[parent.Index];var hs=r.Styles[n.Index];
                if(ps.IsRow||ps.Wrap||ps.Align!="stretch"||ps.Justify!="start"||NativeAuthoring.PercentFlowHost(r,parent)||
                    s.IsAbsolute||s.Anchor!="none"||s.Grow!=0||s.Width.IsPercent||s.Height.IsPercent||
                    s.Has("margin")||s.Has("shrink")||s.Has("max-height")||
                    !NativeAuthoring.SpaceBetweenItem(n,hs)||NativeAuthoring.NeedsFlowSlot(hs))
                    Error(r,n,"Use a vertical stretch/start section, ordinary flow toggle/body, intrinsic or fixed height, and no body margins, grow, shrink or maximum height.");
                if(NativeAuthoring.Flag(n,"hidden")||NativeAuthoring.Flag(n,"disabled")||hs.IsDisplayNone||
                    NativeAuthoring.Flag(body,"hidden")||s.IsDisplayNone||n.HasAttribute("keep")||body.HasAttribute("keep")||
                    NativeLifecycle.Uses(body,s)||NativeMotion.UsesMotion(body))
                    Error(r,n,"Disclosure owns the body's visibility and layout; use enabled, visible source-owned elements and no independent body motion.");
                if(!AuiNum.TryParse(n.Get("disclosure-duration","0"),out var time)||float.IsNaN(time)||float.IsInfinity(time)||time<0||time>2||(time>0&&time<.016f))
                    Error(r,n,"disclosure-duration is zero (instant) or 0.016–2 seconds.");
                if(n.HasAttribute("disclosure-group"))
                {
                    var group=Group(r,n);
                    if(group==null||group!=parent.Parent||(group.Tag!="panel"&&group.Tag!="div"))
                    {Error(r,n,"An accordion group must name the panel/div directly containing its section panels.");continue;}
                    if(!groups.ContainsKey(group))groups[group]=0;
                    if(NativeAuthoring.Flag(n,"checked"))groups[group]++;
                }
            }
            foreach(var pair in groups)
                if(pair.Value>1)Error(r,pair.Key,"At most one accordion section may start checked.");
        }
    }
}
