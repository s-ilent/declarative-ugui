// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;

namespace Armagan.AUI.Core
{
    public sealed class AuiSdfGradient
    {
        public float Angle;
        public readonly List<AuiColor> Colors=new List<AuiColor>();
        public readonly List<float> Positions=new List<float>();
    }

    public struct AuiSdfShadow
    {
        public float X,Y,Blur;
        public AuiColor Color;
        public bool Inset;
    }

    public sealed class AuiShaderOverride
    {
        public string Name,Kind;
        public float[] Values;
        public AuiColor Color;
    }

    /// <summary>Typed decorative values from the existing AUI cascade.</summary>
    public static class AuiSdfStyle
    {
        public static readonly string[] Properties={
            "border-radius","corner-curve","border-width","border2-color","border2-width",
            "box-shadow","bevel","radial-overlay","hsv-gradient","background-feather"
        };
        public static bool Uses(AuiResolvedStyle s)=>s!=null&&Uses(s,s.Background);
        private static bool Uses(AuiResolvedStyle s,AuiBackground background)
            =>background.Gradient!=null||Properties.Any(s.Has)||AuiSdfMorph.Uses(s);
        public static bool Supports(AuiNode n)=>n.Tag=="view"||n.Tag=="panel"||n.Tag=="div"||
            n.Tag=="button"||n.Tag=="tab"||n.Tag=="tabs"||n.Tag=="pages"||n.Tag=="page"||n.Tag=="scroll"||IsNativeControl(n);
        public static bool IsNativeControl(AuiNode n)=>n.Tag=="slider"||n.Tag=="toggle"||
            n.Tag=="select"||n.Tag=="input"||n.Tag=="progress";

        public static readonly string[] ControlRoles={"fill","thumb","box","mark","popup","option","selection","scrollbar-track","scrollbar-thumb"};
        public static bool IsPartDecoration(string property)=>property=="background"||property=="border"||property!="background-feather"&&Properties.Contains(property);
        public static bool PartProperty(string name,out string role,out string property)
        {
            foreach(var candidate in ControlRoles)
            {
                int length=candidate.Length;
                if(name.Length<=length||name[length]!='-'||!name.StartsWith(candidate,StringComparison.Ordinal))continue;
                string suffix=name.Substring(length+1);
                if(IsPartDecoration(suffix)){role=candidate;property=suffix;return true;}
            }
            role=property=null;return false;
        }
        public static bool AllowsPart(AuiNode n,string role)
        {
            switch(n.Tag)
            {
                case "slider": return role=="fill"||role=="thumb";
                case "progress": return role=="fill";
                case "scroll": return IsScrollbarPart(role);
                case "toggle": return role=="box"||role=="mark";
                case "select": return role=="popup"||role=="option"||role=="selection";
                default:return false;
            }
        }
        public static bool IsScrollbarPart(string role)=>role=="scrollbar-track"||role=="scrollbar-thumb";
        // Project already-cascaded declarations to the existing panel recipe.
        public static AuiResolvedStyle Part(AuiResolvedStyle owner,string role)
        {
            AuiResolvedStyle part=null;
            string prefix=role+"-";
            foreach(var kv in owner.Values)
            {
                if(!kv.Key.StartsWith(prefix,StringComparison.Ordinal))continue;
                string suffix=kv.Key.Substring(prefix.Length);
                if(!IsPartDecoration(suffix))continue;
                if(part==null)part=new AuiResolvedStyle();
                part.Values[suffix]=kv.Value;
            }
            if(owner.HasStateRules)
            {
                string stateKey=prefix+"background";
                foreach(var state in owner.States)
                    if(state.Value.TryGetValue(stateKey,out var bg))
                    {
                        if(part==null)part=new AuiResolvedStyle();
                        part.States[state.Key]=new Dictionary<string,string>{{"background",bg}};
                    }
            }
            // Most elements have no control-part recipes at all. Do not
            // allocate four dictionaries just to discover an empty part.
            if(part==null)return null;
            if(!part.Has("border-radius"))part.Values["border-radius"]="0";
            return part;
        }
        // Runtime checkbox chrome is a leading 18-unit box, with a six-unit label gap.
        public const float ToggleBoxSize=18f, ToggleLabelGap=6f;
        public static bool ProceduralSymbols(AuiResolvedStyle s)=>s.Get("control-symbols")=="procedural";
        public static bool IsSymbolIcon(AuiNode n)=>n.Tag=="icon"&&(n.Get("mode")=="procedural"||n.Get("mode")=="procedural-uv");
        public static bool IsSymbolName(string name)
        {
            switch(name)
            {
                case "check":case "chevron-down":case "chevron-up":case "chevron-left":
                case "chevron-right":case "plus":case "minus":case "close":return true;
                default:return false;
            }
        }
        public static bool HasToggleParts(AuiNode n,AuiResolvedStyle s)=>
            n.Tag=="toggle"&&(Part(s,"box")!=null||Part(s,"mark")!=null||ProceduralSymbols(s));
        public static bool SupportsControlState(AuiNode n,string prop)=>
            n.Tag=="slider"&&prop=="thumb-background"||
            n.Tag=="toggle"&&prop=="box-background"||
            n.Tag=="select"&&(prop=="background"||prop=="option-background")||
            n.Tag=="input"&&prop=="background";
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        public static bool Number(string s,out float x)=>AuiNum.TryParse(s,out x)&&Finite(x);
        static bool Length(string s,out float x)
        {
            x=0;
            if(!AuiLength.TryParse(s,out var l)||!l.IsSet||l.IsAuto||l.IsPercent||!Finite(l.Value)||Math.Abs(l.Value)>1000000f)return false;
            x=l.Value;return true;
        }
        public static bool Color(string s,out AuiColor c)=>AuiColor.TryParse(s,out c)&&
            Finite(c.R)&&Finite(c.G)&&Finite(c.B)&&Finite(c.A)&&
            c.R>=0&&c.R<=1&&c.G>=0&&c.G<=1&&c.B>=0&&c.B<=1&&c.A>=0&&c.A<=1;
        static string[] Words(string s)=>s.Trim().Split((char[])null,StringSplitOptions.RemoveEmptyEntries);

        // Nested rgba() commas are not separators.
        public static List<string> Split(string s,char delimiter)
        {
            var result=new List<string>();int depth=0,start=0;
            for(int i=0;i<s.Length;i++)
            {
                if(s[i]=='(')depth++;
                else if(s[i]==')')depth--;
                else if(s[i]==delimiter&&depth==0){result.Add(s.Substring(start,i-start).Trim());start=i+1;}
                if(depth<0)return null;
            }
            if(depth!=0)return null;
            result.Add(s.Substring(start).Trim());return result;
        }
        public static bool TryGradient(string s,out AuiSdfGradient gradient,out AuiColor tint)
        {
            gradient=null;tint=AuiColor.White;
            const string prefix="linear-gradient(";
            if(s==null||!s.StartsWith(prefix,StringComparison.Ordinal))return false;
            int depth=1,end=prefix.Length;
            for(;end<s.Length;end++)
            {
                if(s[end]=='(')depth++;
                else if(s[end]==')'&&--depth==0)break;
            }
            if(depth!=0)return false;
            string rest=s.Substring(end+1).Trim();
            if(rest.Length>0&&!Color(rest,out tint))return false;
            var args=Split(s.Substring(prefix.Length,end-prefix.Length),',');
            if(args==null||args.Count<3||args.Count>5)return false;
            string angle=args[0];
            if(!angle.EndsWith("deg",StringComparison.Ordinal)||!Number(angle.Substring(0,angle.Length-3),out float degrees))return false;
            var g=new AuiSdfGradient{Angle=(degrees%360+360)%360};
            for(int i=1;i<args.Count;i++)
            {
                string raw=args[i];float pos=float.NaN;
                int space=raw.LastIndexOf(' ');
                if(space>=0&&raw.EndsWith("%",StringComparison.Ordinal))
                {
                    if(!Number(raw.Substring(space+1,raw.Length-space-2),out pos))return false;
                    pos/=100;raw=raw.Substring(0,space).Trim();
                }
                if((!float.IsNaN(pos)&&(pos<0||pos>1))||!Color(raw,out var color))return false;
                g.Positions.Add(pos);g.Colors.Add(color);
            }
            int last=g.Positions.Count-1;
            if(float.IsNaN(g.Positions[0]))g.Positions[0]=0;
            if(float.IsNaN(g.Positions[last]))g.Positions[last]=1;
            for(int left=0;left<last;)
            {
                int right=left+1;
                while(float.IsNaN(g.Positions[right]))right++;
                float a=g.Positions[left],b=g.Positions[right];
                if(b<=a)return false;
                for(int j=left+1;j<right;j++)g.Positions[j]=a+(b-a)*(j-left)/(right-left);
                left=right;
            }
            gradient=g;return true;
        }
        public static bool TryRadii(string s,out AuiBox radii)
        {
            radii=new AuiBox();var words=Words(s);
            if(words.Length<1||words.Length>4||!words.All(w=>Length(w,out float l)&&l>=0))return false;
            return AuiBox.TryParse(string.Join(" ",words),out radii);
        }
        // CSS edge order: top, right, bottom, left; two values are vertical/horizontal.
        public static bool TryFeather(string s,out AuiBox edges)
        {
            edges=new AuiBox();
            return s=="none"||TryRadii(s,out edges);
        }
        public static bool HasFeather(AuiResolvedStyle s,out AuiBox edges)
        {
            edges=new AuiBox();
            return s.Has("background-feather")&&TryFeather(s.Get("background-feather"),out edges)&&
                (edges.Top>0||edges.Right>0||edges.Bottom>0||edges.Left>0);
        }
        public static bool TryShadow(string s,bool allowInset,out AuiSdfShadow shadow)
        {
            shadow=new AuiSdfShadow();s=s.Trim();
            if(s.StartsWith("inset ",StringComparison.Ordinal))
            {
                if(!allowInset)return false;
                shadow.Inset=true;s=s.Substring(6).Trim();
            }
            var f=s.Split((char[])null,4,StringSplitOptions.RemoveEmptyEntries);
            return f.Length==4&&Length(f[0],out shadow.X)&&Length(f[1],out shadow.Y)&&
                Length(f[2],out shadow.Blur)&&shadow.Blur>=0&&Color(f[3],out shadow.Color);
        }
        public static bool TryShadows(string s,out List<AuiSdfShadow> shadows)
        {
            shadows=new List<AuiSdfShadow>();if(s=="none")return true;
            var parts=Split(s,',');if(parts==null)return false;
            foreach(string part in parts)
            {
                if(!TryShadow(part,true,out var shadow))return false;
                shadows.Add(shadow);
            }
            return shadows.Count(x=>x.Inset)<=2&&shadows.Count(x=>!x.Inset)<=1;
        }
        public static bool TryRadial(string s,out float[] values,out AuiColor color)
        {
            values=new float[5];color=AuiColor.Transparent;
            var f=s.Split((char[])null,6,StringSplitOptions.RemoveEmptyEntries);
            if(f.Length!=6)return false;
            for(int i=0;i<5;i++)if(!Number(f[i],out values[i]))return false;
            return values[2]>0&&values[3]>0&&values[4]>=0&&values[4]<=1&&Color(f[5],out color);
        }
        public static bool TryHsv(string s,out float[] values)
        {
            values=new float[4];var f=Words(s);if(f.Length!=4)return false;
            for(int i=0;i<4;i++)if(!Number(f[i],out values[i]))return false;
            return true;
        }
        public static bool TryOverrides(string raw,out List<AuiShaderOverride> values)
        {
            values=new List<AuiShaderOverride>();
            if(raw=="none")return true;
            var parts=Split(raw,',');if(parts==null)return false;
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var part in parts)
            {
                int start=part.IndexOf('(');
                if(start<1||!part.EndsWith(")",StringComparison.Ordinal))return false;
                string kind=part.Substring(0,start);
                var args=Split(part.Substring(start+1,part.Length-start-2),',');
                if(args==null||args.Count!=2)return false;
                string name=args[0];
                if(name.Length<2||name[0]!='_'||name.Any(ch=>!(char.IsLetterOrDigit(ch)||ch=='_'))||!names.Add(name))return false;
                // These are controlled by the Image/Mask system or by generated geometry.
                if(name.StartsWith("_Stencil",StringComparison.Ordinal)||name=="_MainTex"||name=="_ClipRect"||
                    name=="_ColorMask"||name=="_UseUIAlphaClip"||name.StartsWith("_UIMask",StringComparison.Ordinal)||
                    name=="_ShadowOnly"||name=="_ShadowPadding")return false;
                var value=new AuiShaderOverride{Name=name,Kind=kind};
                if(kind=="color"){if(!Color(args[1],out value.Color))return false;}
                else if(kind=="float"||kind=="vector")
                {
                    var fields=Words(args[1]);int count=kind=="float"?1:4;
                    if(fields.Length!=count)return false;
                    value.Values=new float[count];
                    for(int i=0;i<count;i++)if(!Number(fields[i],out value.Values[i]))return false;
                }
                else return false;
                values.Add(value);
            }
            return true;
        }
        public static bool Valid(string property,string value)
        {
            if(PartProperty(property,out _,out var decoration))property=decoration;
            switch(property)
            {
                case "border-radius":return TryRadii(value,out _);
                case "background-feather":return TryFeather(value,out _);
                case "corner-curve":return value=="circular"||value=="parabolic"||value=="cubic";
                case "border-width":case "border2-width":return Length(value,out float w)&&w>=0;
                case "border2-color":return Color(value,out _);
                case "box-shadow":return TryShadows(value,out _);
                case "bevel":return TryShadow(value,false,out _);
                case "radial-overlay":return TryRadial(value,out _,out _);
                case "hsv-gradient":return TryHsv(value,out _);
                case "shader-properties":return TryOverrides(value,out _);
                default:return true;
            }
        }
        public static void Validate(AuiCompileResult r,bool authoringOnly)
        {
            foreach(var n in r.Doc.Nodes)
            {
                var s=r.Styles[n.Index];var bg=s.Background;bool sdf=Uses(s,bg);
                void Error(string message)=>r.Diagnostics.Error("DUI310",message,n.Line,n.Column,n.Tag.Length+1);
                if(s.Has("control-symbols")&&n.Tag!="select"&&n.Tag!="toggle")
                    Error("control-symbols is supported on select and toggle.");
                if(s.States.Values.Any(state=>state.ContainsKey("control-symbols")))
                    Error("control-symbols is a normal-state bake-only choice.");
                if(n.Tag=="progress"&&!authoringOnly)
                {
                    if(!Number(n.Get("min","0"),out float min)||!Number(n.Get("max","1"),out float max)||
                        !Number(n.Get("value",n.Get("min","0")),out float value)||min>=max||value<min||value>max)
                        Error("Progress requires finite min < max and a value within the range.");
                    if(n.HasAttribute("bind")&&n.HasAttribute("value"))
                        Error("Use either a progress binding or a literal value, not both.");
                    if(s.HasStateRules||n.Parent!=null&&n.Parent.Tag=="repeat"&&n.Parent.HasAttribute("onselect"))
                        Error("Progress is read-only; put interactive state rules or row selection on an enclosing panel.");
                }
                if(!authoringOnly&&HasToggleParts(n,s)&&(NativeTooltip.HasContentChildren(n)||n.HasAttribute("icon")))
                    Error("A procedural runtime toggle uses its own checkmark; use a literal or keyed label, not an icon or child hierarchy.");
                foreach(var binding in s.Bound.Keys)
                    if(PartProperty(binding,out var boundRole,out _)&&(authoringOnly||(n.Tag!="slider"&&n.Tag!="progress"&&n.Tag!="toggle"&&n.Tag!="select")||!AllowsPart(n,boundRole)||!s.Has(binding)))
                        Error("A bound part tint requires an explicit normal-state "+binding+" recipe on a supported runtime control.");
                foreach(var role in ControlRoles)
                {
                    var part=Part(s,role);
                    if(part==null)continue;
                    if(!AllowsPart(n,role))
                        Error("Procedural "+role+" decoration requires a matching supported control.");
                    if(IsScrollbarPart(role)&&(!authoringOnly?r.Doc.Root.Get("backend")!="native":r.Doc.Root.Get("backend")=="baked"))
                        Error("Procedural scrollbar parts require native layout.");
                    if(IsScrollbarPart(role)&&part.HasStateRules)
                        Error("Scrollbar recipes are static; the native Scrollbar owns its own interaction tint.");
                    var partBg=part.Background;
                    if(!partBg.IsSet||partBg.IsNone||partBg.Sprite!=null||partBg.HasMaterial)
                        Error(role+"-background requires an explicit color or gradient.");
                    if(part.Has("box-shadow")&&TryShadows(part.Get("box-shadow"),out var partShadows)&&partShadows.Any(sh=>!sh.Inset&&sh.Color.A>0))
                        Error("Control parts support inset shadows only; wrap in a panel for exterior shadows.");
                    foreach(var state in part.States.Values)
                        if(!IsScrollbarPart(role)&&(!(authoringOnly?SupportsControlState(n,role+"-background"):(n.Tag=="slider"&&(role=="fill"||role=="thumb")||n.Tag=="toggle"&&(role=="box"||role=="mark")||n.Tag=="select"&&(role=="popup"||role=="option"||role=="selection")))||
                            !AuiBackground.TryParse(state["background"],out var tint)||tint.IsNone||tint.Gradient!=null||tint.Sprite!=null||tint.HasMaterial))
                            Error("State "+role+"-background must be a plain color on the control's Selectable target.");
                }
                if(!authoringOnly&&n.Tag=="option"&&n.Parent!=null&&Part(r.Styles[n.Parent.Index],"option")!=null)
                {
                    foreach(var state in s.States.Values)
                    {
                        if(state.TryGetValue("background",out var optionTint)&&
                            (!AuiBackground.TryParse(optionTint,out var tint)||tint.Gradient!=null||tint.Sprite!=null||tint.HasMaterial))
                            Error("Procedural option state backgrounds may change tint, not the baked recipe.");
                        if(state.ContainsKey("border"))Error("Procedural option borders are baked on the parent select.");
                    }
                }
                if(sdf)
                {
                    // The typed native runtime's modal builder uses the same SDF
                    // background path as panels, including its separate raycast scrim.
                    bool nativeModal=n.Tag=="modal"&&(authoringOnly||r.Doc.Root.Get("backend")=="native");
                    if((!Supports(n)&&!nativeModal)||IsNativeControl(n)&&!authoringOnly&&n.Tag!="slider"&&n.Tag!="progress"&&n.Tag!="toggle"&&n.Tag!="select"&&n.Tag!="input")Error("Procedural chrome requires a supported panel or native authoring control.");
                    if(n.Tag=="slider"&&s.Has("box-shadow")&&TryShadows(s.Get("box-shadow"),out var trackShadows)&&trackShadows.Any(sh=>!sh.Inset&&sh.Color.A>0))
                        Error("A slider track supports inset shadows only; wrap in a panel for exterior shadows.");
                    if(bg.Sprite!=null||bg.HasMaterial||n.HasAttribute("material"))Error("Procedural and sprite/custom-material backgrounds are separate paths; wrap the material/image in a styled panel.");
                    if(!bg.IsSet||bg.IsNone)Error("Procedural chrome requires an explicit background; use transparent gradient stops for an unfilled shape.");
                    if(s.Bound.ContainsKey("border"))Error("Procedural border colour is baked; animate background tint or opacity instead.");
                }
                if(HasFeather(s,out _))
                {
                    if(n.Tag!="panel"&&n.Tag!="div"&&!(authoringOnly&&n.Tag=="modal"))
                        Error("background-feather requires a panel, div or native modal; wrap controls in a feathered panel.");
                    if(n.Get("clip")=="true")
                        Error("The feather extends outside the owner; put clip on an enclosing or inner panel.");
                    if(bg.Gradient!=null||s.Has("hsv-gradient")||s.Has("radial-overlay")||s.Has("bevel")||
                        s.Has("corner-curve")&&s.Get("corner-curve")!="circular"||
                        s.Has("shader-properties")||AuiSdfMorph.Uses(s)||
                        s.Has("box-shadow")&&TryShadows(s.Get("box-shadow"),out var featherShadows)&&featherShadows.Any(sh=>sh.Inset&&sh.Color.A>0))
                        Error("Feathered backgrounds support solid fills, circular corners, inset border bands and exterior shadows. Layer other decorations separately.");
                    if(s.Bound.ContainsKey("background")||s.States.Values.Any(state=>state.ContainsKey("background")))
                        Error("Feather fill color and opacity are baked; fade the containing CanvasGroup or use a separate backdrop panel.");
                }
                if(s.Bound.ContainsKey("background-feather")||s.States.Values.Any(state=>state.ContainsKey("background-feather")))
                    Error("background-feather is a normal-state bake-only geometry property.");
                if(AuiSdfMorph.Uses(s))
                {
                    if(!authoringOnly||NativeMotion.Owner(n)==null||!(n.Tag=="button"||n.Tag=="panel"||n.Tag=="div"))
                        Error("Procedural radius/width state transitions require a native animated button or its panel target.");
                    if(s.States.Values.Any(state=>state.ContainsKey("background")))
                        Error("Geometry transitions reserve Image RGB for their three weights; keep background constant and animate opacity or a separate decoration.");
                    if(s.Has("box-shadow")&&TryShadows(s.Get("box-shadow"),out var shadows)&&shadows.Any(sh=>!sh.Inset&&sh.Color.A>0))
                        Error("An exterior shadow cannot follow a procedural geometry transition. Use inset shadows or a separate stationary shadow.");
                    if(!AuiSdfMorph.TryCreate(s,out _))
                        Error("State corner radii must lie between two shared radius vectors; use intermediate values on the same segment.");
                }
                if(s.Has("shader-properties")&&TryOverrides(s.Get("shader-properties"),out var overrides)&&overrides.Count>0)
                {
                    if(sdf)
                    {
                        foreach(var entry in overrides)
                            if(entry.Name!="_Softness"&&entry.Name!="_ColorAffectInner"&&entry.Name!="_Fill"&&
                                entry.Name!="_HSVShift"&&entry.Name!="_HSVDir"&&entry.Name!="_Radial"&&entry.Name!="_RadialColor"&&entry.Name!="_RadialSoftness"&&
                                !(entry.Name=="_MorphRawWeights"&&AuiSdfMorph.Uses(s)&&entry.Kind=="float"&&
                                    (entry.Values[0]==0||entry.Values[0]==1)))
                                Error("Procedural shader override '"+entry.Name+"' is not independent of the generated geometry/style.");
                    }
                    else if(!authoringOnly||!(Supports(n)||n.Tag=="image")||(!bg.HasMaterial&&!n.HasAttribute("material")))
                        Error("Custom shader overrides require an explicit material on an editor-only Image/panel. Runtime procedural panels support their own safe overrides.");
                }
                foreach(var state in s.States.Values)
                {
                    if(state.TryGetValue("background",out var raw)&&AuiBackground.TryParse(raw,out var other))
                    {
                        if(other.Gradient!=null&&(!sdf||raw!=s.Get("background")))
                            Error("Gradient stops are baked. Use a plain state background colour to tint the existing gradient.");
                        if(sdf&&(other.Sprite!=null||other.HasMaterial))Error("A procedural panel cannot swap sprite or material in a state.");
                    }
                    if(sdf&&state.ContainsKey("border"))Error("Procedural border colour is baked; animate background tint or opacity instead.");
                }
            }
        }
    }
}
