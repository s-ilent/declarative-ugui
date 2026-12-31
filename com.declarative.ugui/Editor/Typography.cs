// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using Armagan.AUI.Core;
using TMPro;
using UnityEngine;

namespace DeclarativeUGUI.Editor
{
    public sealed class Typography
    {
        readonly string source;
        readonly AuiCompileResult result;
        readonly TMP_FontAsset defaultFont;
        // A Typography instance belongs to one resolved view/import, not a global cache.
        readonly Dictionary<(AuiNode,AuiResolvedStyle),(string path,bool exact,bool italic)> fontPaths =
            new Dictionary<(AuiNode,AuiResolvedStyle),(string,bool,bool)>();
        readonly Dictionary<(Type,string),UnityEngine.Object> loaded = new Dictionary<(Type,string),UnityEngine.Object>();
        T Load<T>(string reference) where T:UnityEngine.Object
        {
            if(string.IsNullOrEmpty(reference))return null;
            var key=(typeof(T),reference);
            if(!loaded.TryGetValue(key,out var asset))
                loaded[key]=asset=AuthoringCompiler.Load<T>(source,reference);
            return asset as T;
        }
        public Typography(string source,AuiCompileResult result,TMP_FontAsset defaultFont)
        { this.source=source; this.result=result; this.defaultFont=defaultFont; }
        public static string Unquote(string value)
        {
            value=value?.Trim();
            if(string.IsNullOrEmpty(value))return null;
            if(value.StartsWith("url(",StringComparison.Ordinal)&&value.EndsWith(")"))value=value.Substring(4,value.Length-5).Trim();
            if(value.Length>=2&&(value[0]=='\"'||value[0]=='\'')&&value[value.Length-1]==value[0])value=value.Substring(1,value.Length-2);
            return value;
        }
        string Origin(AuiResolvedStyle style,string key)
        {
            if(style.Sources.TryGetValue(key,out var decl))
                foreach(var sheet in result.Sheets)
                    if(sheet.Rules.Any(rule=>rule.Declarations.Contains(decl)))return sheet.File;
            return source;
        }
        public string FontPath(AuiNode n,AuiResolvedStyle s,out bool exactFace,out bool italicFace)
        {
            var key=(n,s);
            if(!fontPaths.TryGetValue(key,out var resolved))
            {
                var path=ResolveFontPath(n,s,out var exact,out var italic);
                fontPaths[key]=resolved=(path,exact,italic);
            }
            exactFace=resolved.exact;italicFace=resolved.italic;return resolved.path;
        }
        string ResolveFontPath(AuiNode n,AuiResolvedStyle s,out bool exactFace,out bool italicFace)
        {
            exactFace=false; italicFace=false;
            if(n.HasAttribute("font-asset"))return AuthoringCompiler.AssetPath(source,n.Get("font-asset"));
            string family=Unquote(s.Get("font-family"));
            if(string.IsNullOrEmpty(family)||family=="default")return null;
            var faces=result.Sheets.SelectMany(sheet=>sheet.FontFaces).Where(face=>Unquote(face.Find("font-family")?.Value)==family).ToList();
            if(faces.Count!=0)
            {
                bool italic=s.Get("font-style")=="italic";
                int Weight(AuiStyleRule face)=>AuiNum.ParseWeight(face.Find("font-weight")?.Value??"400");
                bool Italic(AuiStyleRule face)=>face.Find("font-style")?.Value=="italic";
                // Last declaration wins for a duplicate face. Prefer requested style and closest weight.
                var face=faces.AsEnumerable().Reverse().OrderBy(f=>Italic(f)==italic?0:1).ThenBy(f=>Math.Abs(Weight(f)-s.FontWeight)).First();
                exactFace=true; italicFace=Italic(face);
                return AuthoringCompiler.AssetPath(face.Sheet.File,Unquote(face.Find("src")?.Value));
            }
            return AuthoringCompiler.AssetPath(Origin(s,"font-family"),family);
        }
        public string MaterialPath(AuiNode n,AuiResolvedStyle s)
        {
            if(n.Tag=="text"&&n.HasAttribute("material"))return AuthoringCompiler.AssetPath(source,n.Get("material"));
            var v=Unquote(s.Get("font-material"));
            return v==null||v=="none"?null:AuthoringCompiler.AssetPath(Origin(s,"font-material"),v);
        }
        public TMP_FontAsset Font(AuiNode n,AuiResolvedStyle s,out bool exact,out bool italic)
        {
            var p=FontPath(n,s,out exact,out italic);
            return p!=null?Load<TMP_FontAsset>(p):defaultFont!=null?defaultFont:TMP_Settings.instance!=null?TMP_Settings.defaultFontAsset:null;
        }
        public void Apply(TextMeshProUGUI tmp,AuiNode n,AuiResolvedStyle s)
        {
            tmp.font=Font(n,s,out bool exact,out bool italicFace);
            string mat=MaterialPath(n,s);
            tmp.fontSharedMaterial=mat!=null?Load<Material>(mat):tmp.font!=null?tmp.font.material:null;
            tmp.fontSize=s.FontSize;tmp.enableAutoSizing=false;
            // A selected physical face already has its own weight. Do not embolden it a second time.
            tmp.fontWeight=exact?(FontWeight)400:(FontWeight)Mathf.Clamp(s.FontWeight,100,900);
            tmp.fontStyle=s.Get("font-style")=="italic"&&!italicFace?FontStyles.Italic:FontStyles.Normal;
            tmp.characterSpacing=s.Number("letter-spacing",0);tmp.lineSpacing=s.Number("line-spacing",0);
        }
        // TMP owns span formatting, fallback glyphs, inline sprite mesh generation and line breaking.
        // Do not construct independent label GameObjects for inline runs.
        public TMP_SpriteAsset SpriteAsset(AuiNode n)
        {
            if (!AuiAnalyzer.IsRichText(n)) return null;
            string reference=n.Get("sprite-asset");
            return string.IsNullOrEmpty(reference)||reference=="default"
                ? (TMP_Settings.instance!=null?TMP_Settings.defaultSpriteAsset:null)
                : Load<TMP_SpriteAsset>(reference);
        }
        public void ApplyRichText(TextMeshProUGUI tmp,AuiNode n,AuiResolvedStyle s,bool button)
        {
            tmp.richText=AuiAnalyzer.IsRichText(n);
            tmp.spriteAsset=SpriteAsset(n);
            string align=s.Get("text-align")??(button?"center":"left");
            string vertical=n.Get("valign","middle");
            if(vertical=="top")
                tmp.alignment=align=="center"?TextAlignmentOptions.Top:align=="right"?TextAlignmentOptions.TopRight:TextAlignmentOptions.TopLeft;
            else if(vertical=="bottom")
                tmp.alignment=align=="center"?TextAlignmentOptions.Bottom:align=="right"?TextAlignmentOptions.BottomRight:TextAlignmentOptions.BottomLeft;
            else
                tmp.alignment=align=="center"?TextAlignmentOptions.Center:align=="right"?TextAlignmentOptions.Right:TextAlignmentOptions.Left;
        }
        public IEnumerable<string> Dependencies(bool includeImplicit=true)
        {
            foreach(var entry in DependencyEntries(includeImplicit))yield return entry.path;
        }
        internal IEnumerable<(string path,bool explicitReference)> DependencyEntries(bool includeImplicit=true)
        {
            foreach(var face in result.Sheets.SelectMany(sheet=>sheet.FontFaces))
                yield return (AuthoringCompiler.AssetPath(face.Sheet.File,Unquote(face.Find("src")?.Value)),true);
            if(result.Styles==null||result.Doc==null)yield break;
            foreach(var n in result.Doc.Nodes)
            {
                if(!NativeAuthoring.HasLabel(n))continue;
                var s=result.Styles[n.Index];if(s==null)continue;
                var fontPath=FontPath(n,s,out _,out _);
                yield return (fontPath,true);
                yield return (MaterialPath(n,s),true);
                // Explicit paths already record missing and present inputs.
                if(includeImplicit&&fontPath==null)
                {
                    var font=Font(n,s,out _,out _);
                    if(font!=null)yield return (UnityEditor.AssetDatabase.GetAssetPath(font),false);
                }
                bool explicitSprite=n.HasAttribute("sprite-asset")&&n.Get("sprite-asset")!="default";
                if(explicitSprite)yield return (AuthoringCompiler.AssetPath(source,n.Get("sprite-asset")),true);
                else if(includeImplicit)
                {
                    var sprites=SpriteAsset(n);
                    if(sprites!=null)yield return (UnityEditor.AssetDatabase.GetAssetPath(sprites),false);
                }
            }
        }
        public void Validate()
        {
            foreach(var face in result.Sheets.SelectMany(sheet=>sheet.FontFaces))
            {
                string family=Unquote(face.Find("font-family")?.Value), src=Unquote(face.Find("src")?.Value);
                string style=face.Find("font-style")?.Value??"normal";
                if(string.IsNullOrEmpty(family)||family=="default"||string.IsNullOrEmpty(src)||AuiNum.ParseWeight(face.Find("font-weight")?.Value??"400")==0||(style!="normal"&&style!="italic")||AuthoringCompiler.Load<TMP_FontAsset>(face.Sheet.File,src)==null)
                    result.Diagnostics.Items.Add(new AuiDiagnostic(AuiSeverity.Error,"DUI101","Invalid @font-face: specify a family, local TMP font asset src, supported weight and normal/italic style.",face.Sheet.File,face.Line,face.Column,10));
            }
            foreach(var n in result.Doc.Nodes)
            {
                if(!NativeAuthoring.HasLabel(n))continue;
                var s=result.Styles[n.Index];
                string family=Unquote(s.Get("font-family"));
                bool explicitFont=n.HasAttribute("font-asset")||family!=null&&family!="default";
                var font=Font(n,s,out _,out _);
                if(font==null||explicitFont&&FontPath(n,s,out _,out _)==null)
                    result.Diagnostics.Error("DUI100","TMP font asset or family not found: "+(n.Get("font-asset")??family??"default"),n.Line,n.Column,n.Tag.Length+1);
                if(n.HasAttribute("sprite-asset"))
                {
                    var sprites=SpriteAsset(n);
                    if(sprites==null||sprites.spriteSheet==null||sprites.material==null)
                        result.Diagnostics.Error("DUI102","TMP Sprite Asset with atlas and material not found: "+n.Get("sprite-asset"),n.Line,n.Column,n.Tag.Length+1);
                }
                string material=n.Tag=="text"&&n.HasAttribute("material")?n.Get("material"):Unquote(s.Get("font-material"));
                if(material!=null&&material!="none")
                {
                    var mat=Load<Material>(MaterialPath(n,s));
                    if(mat==null)result.Diagnostics.Error("DUI100","TMP material not found: "+material,n.Line,n.Column,n.Tag.Length+1);
                    else if(font!=null&&mat.HasProperty("_MainTex")&&mat.GetTexture("_MainTex")!=font.atlasTexture)
                        result.Diagnostics.Error("DUI100","TMP material must use the selected font atlas: "+material,n.Line,n.Column,n.Tag.Length+1);
                }
            }
        }
    }
}
