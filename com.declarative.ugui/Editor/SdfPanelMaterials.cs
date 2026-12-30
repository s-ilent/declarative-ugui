// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Armagan.AUI.Core;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace DeclarativeUGUI.Editor
{
    /// <summary>Normalized material subassets per import. Dimensions and vertex tint
    /// never enter the recipe key. No project writes or per-element behaviours.</summary>
    public sealed class SdfPanelMaterials
    {
        public const string ShaderPath="Packages/com.declarative.ugui/Shaders/SdfPanel.shader";
        public const string SymbolUvKeyword="DUI_SYMBOL_UV";
        public const string SymbolShaderPath="Packages/com.declarative.ugui/Shaders/SdfSymbol.shader";
        public const string FlatKeyword="DUI_SDF_FLAT";
        public const string FeatherKeyword="DUI_SDF_FEATHER";
        public const string RoundedKeyword="DUI_SDF_ROUNDED";
        public const string MorphKeyword="DUI_SDF_MORPH";
        public const string CircularKeyword="DUI_SDF_CIRCULAR";
        public const string CircularMorphKeyword="DUI_SDF_MORPH_CIRCULAR";
        public const string ShadowKeyword="DUI_SDF_SHADOW";
        public const string CircularShadowKeyword="DUI_SDF_SHADOW_CIRCULAR";
        public const string CircularSurfaceKeyword="DUI_SDF_SURFACE_CIRCULAR";
        readonly string path;
        readonly AssetImportContext context;
        readonly bool preview;
        readonly Dictionary<string,Material> cache=new Dictionary<string,Material>(StringComparer.Ordinal);
        // Scene regeneration may look up many distinct recipes in the same
        // imported asset. Index its subassets once, on the first cache miss.
        Dictionary<string,Material> importedMaterials;
        static readonly Dictionary<string,Material> previewCache=new Dictionary<string,Material>(StringComparer.Ordinal);
        public SdfPanelMaterials(string path,AssetImportContext context=null,bool preview=false)
        {this.path=path;this.context=context;this.preview=preview;}

        public static void ClearPreview()
        {
            foreach(var m in previewCache.Values)if(m!=null)UnityEngine.Object.DestroyImmediate(m);
            previewCache.Clear();
        }
        // The live preview can stage a new hierarchy while the previous one
        // remains visible. Retire only recipes no remaining Image references.
        public static void PrunePreview()
        {
            if(previewCache.Count==0)return;
            var used=new HashSet<Material>();
            foreach(var image in Resources.FindObjectsOfTypeAll<Image>())
                if(image!=null&&image.material!=null)used.Add(image.material);
            foreach(var entry in previewCache.ToArray())
            {
                if(entry.Value!=null&&used.Contains(entry.Value))continue;
                if(entry.Value!=null)UnityEngine.Object.DestroyImmediate(entry.Value);
                previewCache.Remove(entry.Key);
            }
        }
        [InitializeOnLoadMethod]
        static void Hook()
        {
            AssemblyReloadEvents.beforeAssemblyReload+=ClearPreview;
            EditorApplication.quitting+=ClearPreview;
        }
        static Color C(AuiColor c)=>new Color(c.R,c.G,c.B,c.A);
        static Vector4 Dir(float degrees)
        {
            float a=(degrees%360)*Mathf.Deg2Rad;
            return new Vector4(Mathf.Sin(a),Mathf.Cos(a),0,0);
        }
        static string F(float x)=>x.ToString("R",CultureInfo.InvariantCulture);
        sealed class Config
        {
            public readonly Dictionary<string,float> Floats=new Dictionary<string,float>();
            public readonly Dictionary<string,Vector4> Vectors=new Dictionary<string,Vector4>();
            public readonly Dictionary<string,Color> Colors=new Dictionary<string,Color>();
            float Scalar(string name)=>Floats.TryGetValue(name,out var value)?value:0;
            Vector4 Vector(string name)=>Vectors.TryGetValue(name,out var value)?value:Vector4.zero;
            bool Visible(string name)=>Colors.TryGetValue(name,out var color)&&color.a>0;
            bool DropInvisibleLayer(string name)
            {
                if(Visible(name+"Color"))return false;
                Colors.Remove(name+"Color");
                Vectors.Remove(name);
                return true;
            }

            // Normalize only the generated panel contract, after typed overrides
            // and morph endpoints have been applied. No rounding of active
            // values: nearby colours, radii and stop positions stay distinct.
            public void NormalizePanel()
            {
                bool morph=Vectors.ContainsKey("_MorphRadii");
                var radii=Vector("_Radii");
                if(!morph&&radii.x<=0&&radii.y<=0&&radii.z<=0&&radii.w<=0)
                    Floats["_CornerType"]=0;
                // Exterior-only recipes contain no surface stack.
                if(Scalar("_ShadowOnly")>.5f)return;

                bool shadow1Off=DropInvisibleLayer("_Shadow1");
                bool shadow2Off=DropInvisibleLayer("_Shadow2");
                bool bevelOff=DropInvisibleLayer("_Highlight");
                // Do not move a visible shadow between slots: the bevel is
                // composited between those slots.
                bool radialOff=DropInvisibleLayer("_Radial");
                if(radialOff)Floats.Remove("_RadialSoftness");

                var hsv=Vector("_HSVShift");
                if(Mathf.Abs(hsv.x)<=1e-6f&&Mathf.Abs(hsv.y)<=1e-6f&&Mathf.Abs(hsv.z)<=1e-6f)
                {
                    Vectors.Remove("_HSVShift");
                    Vectors.Remove("_HSVDir");
                }
                if(Scalar("_Softness")<=0)Floats.Remove("_Softness");
                if(Scalar("_StopCount")>1.5f||
                    Colors.TryGetValue("_Fill",out var fill)&&fill.Equals(Color.white))
                    Colors.Remove("_Fill");

                // Morph widths are independently animated; do not simplify
                // their endpoint colours or geometry using the normal state.
                bool bordersOff=false;
                if(!morph)
                {
                    var widths=Vector("_BorderWidths");
                    bool first=widths.x>0&&Visible("_Border1Color");
                    bool second=widths.y>0&&Visible("_Border2Color");
                    if(!second){Colors.Remove("_Border2Color");widths.y=0;}
                    if(!first)
                    {
                        Colors.Remove("_Border1Color");
                        // Even an invisible first band offsets the second.
                        if(!second)widths.x=0;
                    }
                    Vectors["_BorderWidths"]=widths;
                    bordersOff=!first&&!second;
                }
                if(Scalar("_ColorAffectInner")==0||
                    bordersOff&&shadow1Off&&shadow2Off&&bevelOff&&radialOff)
                    Floats.Remove("_ColorAffectInner");
            }

            public string Key(string source)
            {
                var text=new StringBuilder(source);
                foreach(var f in Floats.OrderBy(x=>x.Key,StringComparer.Ordinal))text.Append(f.Key).Append('=').Append(F(f.Value)).Append(';');
                foreach(var v in Vectors.OrderBy(x=>x.Key,StringComparer.Ordinal))
                    text.Append(v.Key).Append('=').Append(F(v.Value.x)).Append(',').Append(F(v.Value.y)).Append(',').Append(F(v.Value.z)).Append(',').Append(F(v.Value.w)).Append(';');
                foreach(var c in Colors.OrderBy(x=>x.Key,StringComparer.Ordinal))
                    text.Append(c.Key).Append('=').Append(F(c.Value.r)).Append(',').Append(F(c.Value.g)).Append(',').Append(F(c.Value.b)).Append(',').Append(F(c.Value.a)).Append(';');
                return "sdf-"+AuiCompiler.Sha1(text.ToString());
            }
            public void Apply(Material m)
            {
                foreach(var f in Floats)m.SetFloat(f.Key,f.Value);
                foreach(var v in Vectors)m.SetVector(v.Key,v.Value);
                foreach(var c in Colors)m.SetColor(c.Key,c.Value);
            }
            // Classify the final material, AFTER typed overrides. Values that
            // are irrelevant to disabled effects must not promote a recipe.
            public void SelectPanelTier(Material m)
            {
                foreach(var keyword in new[]{FlatKeyword,RoundedKeyword,MorphKeyword,CircularKeyword,CircularMorphKeyword,ShadowKeyword,CircularShadowKeyword,CircularSurfaceKeyword,FeatherKeyword})
                    m.DisableKeyword(keyword);

                if(Vectors.ContainsKey("_FeatherEdges"))
                {
                    m.EnableKeyword(FeatherKeyword);
                    return;
                }
                bool circular=m.GetFloat("_CornerType")<.5f;
                if(Vectors.ContainsKey("_MorphRadii"))
                {
                    m.EnableKeyword(circular?CircularMorphKeyword:MorphKeyword);
                    return;
                }
                bool shadow=m.GetFloat("_ShadowOnly")>.5f;
                var widths=m.GetVector("_BorderWidths");
                var hsv=m.GetVector("_HSVShift");
                bool layered=Mathf.Abs(hsv.x)>1e-6f||Mathf.Abs(hsv.y)>1e-6f||Mathf.Abs(hsv.z)>1e-6f||
                    m.GetColor("_RadialColor").a>0||m.GetColor("_Shadow1Color").a>0||
                    m.GetColor("_Shadow2Color").a>0||m.GetColor("_HighlightColor").a>0;
                bool decorated=layered||m.GetFloat("_StopCount")>1.5f||
                    widths.x>0&&m.GetColor("_Border1Color").a>0||
                    widths.y>0&&m.GetColor("_Border2Color").a>0;
                var radii=m.GetVector("_Radii");
                bool square=radii.x<=0&&radii.y<=0&&radii.z<=0&&radii.w<=0;
                if(shadow)
                    m.EnableKeyword(circular||square?CircularShadowKeyword:ShadowKeyword);
                else if(!decorated&&square&&m.GetFloat("_Softness")<=0)
                    m.EnableKeyword(FlatKeyword);
                else if(!decorated&&(circular||square))
                    m.EnableKeyword(RoundedKeyword);
                else if(circular||square)
                    m.EnableKeyword(layered?CircularKeyword:CircularSurfaceKeyword);
                // Native RDNA compilation shows substantially lower register
                // pressure for circular decoration. Noncircular stays unrestricted.
            }

            public void Override(AuiResolvedStyle s,Shader shader)
            {
                if(!s.Has("shader-properties")||!AuiSdfStyle.TryOverrides(s.Get("shader-properties"),out var list))return;
                foreach(var entry in list)
                {
                    int i=shader.FindPropertyIndex(entry.Name);
                    if(i<0)throw new InvalidOperationException("Shader '"+shader.name+"' has no property "+entry.Name);
                    var type=shader.GetPropertyType(i);
                    if(entry.Kind=="float"&&(type==ShaderPropertyType.Float||type==ShaderPropertyType.Range))Floats[entry.Name]=entry.Values[0];
                    else if(entry.Kind=="color"&&type==ShaderPropertyType.Color)Colors[entry.Name]=C(entry.Color);
                    else if(entry.Kind=="vector"&&type==ShaderPropertyType.Vector)
                        Vectors[entry.Name]=new Vector4(entry.Values[0],entry.Values[1],entry.Values[2],entry.Values[3]);
                    else throw new InvalidOperationException("Wrong override type for "+entry.Name+" on "+shader.name);
                }
            }
        }

        static Shader PanelShader()
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if(shader==null)throw new InvalidOperationException("Procedural shader missing: "+ShaderPath);
            return shader;
        }
        Material Get(Config config,Shader shader,Material original=null,string recipeShaderPath=ShaderPath)
        {
            bool panel=original==null&&recipeShaderPath==ShaderPath;
            string source=recipeShaderPath;
            if(original!=null)
            {
                if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(original,out string guid,out long id))
                    throw new InvalidOperationException("Shader overrides need a persistent material asset.");
                source=guid+":"+id.ToString(CultureInfo.InvariantCulture);
            }
            // Retain the pre-normalization key only for scene regeneration
            // against an asset imported with the earlier recipe format.
            string legacyKey=panel&&context==null&&!preview?config.Key(source):null;
            if(panel)config.NormalizePanel();
            string key=config.Key(source);
            var store=preview?previewCache:cache;
            if(store.TryGetValue(key,out var found)&&found!=null)return found;
            if(context==null&&!preview)
            {
                if(importedMaterials==null)
                {
                    importedMaterials=new Dictionary<string,Material>(StringComparer.Ordinal);
                    foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                        if(!importedMaterials.ContainsKey(asset.name))importedMaterials.Add(asset.name,asset);
                }
                if(!importedMaterials.TryGetValue(key,out var existing)||existing==null)
                {
                    // Older imported assets may contain separate equivalent
                    // legacy materials. Never cache that fallback under the
                    // canonical key: another graphic may own a different one.
                    if(legacyKey==null||!importedMaterials.TryGetValue(legacyKey,out existing)||existing==null)
                        throw new InvalidOperationException("Import the .aui before regenerating procedural materials in the scene.");
                    store[legacyKey]=existing;return existing;
                }
                store[key]=existing;return existing;
            }
            var material=original==null?new Material(shader):new Material(original);
            material.name=key;config.Apply(material);
            if(panel)config.SelectPanelTier(material);
            else if(original==null&&recipeShaderPath==SymbolShaderPath&&config.Floats.ContainsKey("_UVGeometry"))
                material.EnableKeyword(SymbolUvKeyword);
            if(context!=null)
            {
                context.DependsOnArtifact(original==null?recipeShaderPath:AssetDatabase.GetAssetPath(original));
                context.AddObjectToAsset(key,material);
            }
            else material.hideFlags=HideFlags.HideAndDontSave;
            store[key]=material;return material;
        }
        static void Shadow(Config c,string name,AuiSdfShadow s)
        {
            c.Colors[name+"Color"]=C(s.Color);
            c.Vectors[name]=new Vector4(s.X,-s.Y,s.Blur,0); // CSS Y down
        }
        static Config Shape(AuiResolvedStyle s)
        {
            var c=new Config();
            var radii=new Vector4(s.Radius,s.Radius,s.Radius,s.Radius);
            if(s.Has("border-radius")&&AuiSdfStyle.TryRadii(s.Get("border-radius"),out var box))
                radii=new Vector4(box.Top,box.Right,box.Bottom,box.Left);
            c.Vectors["_Radii"]=radii;
            c.Floats["_CornerType"]=s.Get("corner-curve")=="parabolic"?1:s.Get("corner-curve")=="cubic"?2:0;
            return c;
        }
        static Vector4 R(AuiBox b)=>new Vector4(b.Top,b.Right,b.Bottom,b.Left);

        public static Color StateTint(AuiResolvedStyle style,string state,Color fallback)
        {
            if(!AuiSdfMorph.TryCreate(style,out var morph))return fallback;
            var weights=morph.State(style,state);
            return new Color(weights[0],weights[1],weights[2],1);
        }

        public void Paint(Image image,AuiResolvedStyle s,Image featherImage=null)
        {
            if(AuiSdfStyle.HasFeather(s,out var edges))
            {
                // Native regeneration supplies an Undo-managed part. Runtime
                // builders use this same baker on a fresh hierarchy.
                if(featherImage==null)
                {
                    var child=new GameObject("SDF feather",typeof(RectTransform),typeof(LayoutElement),typeof(Image));
                    child.transform.SetParent(image.transform,false);
                    featherImage=child.GetComponent<Image>();
                }
                PaintFeather(featherImage,s,edges);
                featherImage.transform.SetAsFirstSibling();
                // Retain the original rectangular hit surface and elemBg
                // reference. Even runtime tint writes cannot expose a hard quad.
                var hit=new Config();
                hit.Colors["_Fill"]=Color.clear;
                image.sprite=null;image.overrideSprite=null;image.type=Image.Type.Simple;image.preserveAspect=false;
                image.color=C(s.Background.Color);image.material=Get(hit,PanelShader());
                return;
            }
            var c=Shape(s);var bg=s.Background;
            if(bg.Gradient!=null)
            {
                var g=bg.Gradient;c.Floats["_StopCount"]=g.Colors.Count;
                c.Vectors["_GradientDir"]=Dir(g.Angle);
                var positions=Vector4.one;
                for(int i=0;i<g.Colors.Count;i++){positions[i]=g.Positions[i];c.Colors["_Stop"+i]=C(g.Colors[i]);}
                c.Vectors["_Stops"]=positions;
            }
            if(s.Has("hsv-gradient")&&AuiSdfStyle.TryHsv(s.Get("hsv-gradient"),out var hsv))
            {
                c.Vectors["_HSVDir"]=Dir(hsv[0]);c.Vectors["_HSVShift"]=new Vector4(hsv[1],hsv[2],hsv[3],0);
            }
            if(s.Color("border",out var border))c.Colors["_Border1Color"]=C(border);
            if(s.Color("border2-color",out var second))c.Colors["_Border2Color"]=C(second);
            c.Vectors["_BorderWidths"]=new Vector4(s.Length("border-width").Resolve(0,s.Has("border")?1:0),
                s.Length("border2-width").Resolve(0,s.Has("border2-color")?1:0),0,0);
            if(s.Has("box-shadow")&&AuiSdfStyle.TryShadows(s.Get("box-shadow"),out var shadows))
            {
                int i=0;foreach(var shadow in shadows)if(shadow.Inset)Shadow(c,"_Shadow"+(++i),shadow);
            }
            if(s.Has("bevel")&&AuiSdfStyle.TryShadow(s.Get("bevel"),false,out var bevel))Shadow(c,"_Highlight",bevel);
            if(s.Has("radial-overlay")&&AuiSdfStyle.TryRadial(s.Get("radial-overlay"),out var radial,out var color))
            {
                c.Colors["_RadialColor"]=C(color);c.Vectors["_Radial"]=new Vector4(radial[0],1-radial[1],radial[2],radial[3]);
                c.Floats["_RadialSoftness"]=radial[4];
            }
            var shader=PanelShader();c.Override(s,shader);
            if(AuiSdfMorph.TryCreate(s,out var morph))
            {
                c.Vectors["_Radii"]=R(morph.From);
                c.Vectors["_MorphRadii"]=R(morph.To);
                c.Vectors["_MorphWidths"]=new Vector4(morph.Min1,morph.Max1,morph.Min2,morph.Max2);
                c.Colors["_MorphTint"]=C(bg.Color);
            }
            image.sprite=null;image.overrideSprite=null;image.type=Image.Type.Simple;image.preserveAspect=false;
            image.color=StateTint(s,"normal",C(bg.Color));image.material=Get(c,shader);
        }
        // A real expanded Image keeps RectMask2D culling and stencil
        // material handling in uGUI. No owner dimensions enter the recipe.
        void PaintFeather(Image image,AuiResolvedStyle s,AuiBox edges)
        {
            var c=Shape(s);
            c.Vectors["_FeatherEdges"]=new Vector4(edges.Left,edges.Right,edges.Bottom,edges.Top);
            c.Colors["_Fill"]=C(s.Background.Color);
            if(s.Color("border",out var border))c.Colors["_Border1Color"]=C(border);
            if(s.Color("border2-color",out var second))c.Colors["_Border2Color"]=C(second);
            c.Vectors["_BorderWidths"]=new Vector4(s.Length("border-width").Resolve(0,s.Has("border")?1:0),
                s.Length("border2-width").Resolve(0,s.Has("border2-color")?1:0),0,0);
            const float guard=2f;
            var rect=image.rectTransform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);
            rect.offsetMin=new Vector2(-edges.Left-guard,-edges.Bottom-guard);
            rect.offsetMax=new Vector2(edges.Right+guard,edges.Top+guard);
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
            var layout=image.GetComponent<LayoutElement>();
            if(layout==null)layout=image.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout=true;
            image.sprite=null;image.overrideSprite=null;image.type=Image.Type.Simple;image.preserveAspect=false;
            image.color=Color.white;image.raycastTarget=false;image.material=Get(c,PanelShader());
        }
        // Immutable, tint-independent recipes; two independent capsule segments
        // also cover a one-stroke symbol by repeating its segment.
        public void PaintSymbol(Image image,string symbol,Color tint,bool uvGeometry=false)
        {
            var c=new Config();
            Vector4 a,b;
            switch(symbol)
            {
                case "check": a=new Vector4(-.28f,.02f,-.08f,-.18f);b=new Vector4(-.08f,-.18f,.29f,.23f);break;
                case "chevron-down": a=new Vector4(-.26f,.12f,0,-.14f);b=new Vector4(0,-.14f,.26f,.12f);break;
                case "chevron-up": a=new Vector4(-.26f,-.12f,0,.14f);b=new Vector4(0,.14f,.26f,-.12f);break;
                case "chevron-left": a=new Vector4(.12f,-.26f,-.14f,0);b=new Vector4(-.14f,0,.12f,.26f);break;
                case "chevron-right": a=new Vector4(-.12f,-.26f,.14f,0);b=new Vector4(.14f,0,-.12f,.26f);break;
                case "plus": a=new Vector4(-.28f,0,.28f,0);b=new Vector4(0,-.28f,0,.28f);break;
                case "minus": a=b=new Vector4(-.28f,0,.28f,0);break;
                case "close": a=new Vector4(-.22f,-.22f,.22f,.22f);b=new Vector4(-.22f,.22f,.22f,-.22f);break;
                default: throw new ArgumentException("Unknown procedural symbol: "+symbol);
            }
            c.Vectors["_SegmentA"]=a;c.Vectors["_SegmentB"]=b;
            if(uvGeometry)c.Floats["_UVGeometry"]=1;
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(SymbolShaderPath);
            if(shader==null)throw new InvalidOperationException("Procedural shader missing: "+SymbolShaderPath);
            image.sprite=null;image.overrideSprite=null;image.type=Image.Type.Simple;image.preserveAspect=false;
            image.color=tint;image.raycastTarget=false;
            image.material=Get(c,shader,recipeShaderPath:SymbolShaderPath);
        }

        public void ApplyCustomOverrides(Image image,AuiResolvedStyle s)
        {
            if(!s.Has("shader-properties")||!AuiSdfStyle.TryOverrides(s.Get("shader-properties"),out var list)||list.Count==0)return;
            var original=image.material;
            if(original==null||!EditorUtility.IsPersistent(original))throw new InvalidOperationException("Shader overrides require an explicit persistent material.");
            var c=new Config();c.Override(s,original.shader);image.material=Get(c,original.shader,original);
        }
        public static bool Outer(AuiResolvedStyle s,out AuiSdfShadow shadow)
        {
            shadow=new AuiSdfShadow();
            if(!s.Has("box-shadow")||!AuiSdfStyle.TryShadows(s.Get("box-shadow"),out var shadows))return false;
            foreach(var sh in shadows)if(!sh.Inset&&sh.Color.A>0){shadow=sh;return true;}
            return false;
        }
        // Expanded, non-raycasting child draws only the exterior contour.
        public void PaintOuter(Image image,AuiResolvedStyle s,AuiSdfShadow shadow)
        {
            var c=Shape(s);Shadow(c,"_Outer",shadow);
            float pad=Mathf.Max(Mathf.Abs(shadow.X),Mathf.Abs(shadow.Y))+shadow.Blur+2;
            c.Floats["_ShadowOnly"]=1;c.Floats["_ShadowPadding"]=pad;
            var rect=image.rectTransform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);
            rect.offsetMin=-Vector2.one*pad;rect.offsetMax=Vector2.one*pad;
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
            image.sprite=null;image.overrideSprite=null;image.type=Image.Type.Simple;image.preserveAspect=false;
            image.color=Color.white;image.raycastTarget=false;image.material=Get(c,PanelShader());
        }
    }
}
