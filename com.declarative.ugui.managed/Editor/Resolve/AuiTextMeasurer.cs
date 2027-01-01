// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Editor/Resolve/AuiTextMeasurer.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using System.Collections.Generic;
using Armagan.AUI.Core;
using DeclarativeUGUI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Armagan.AUI.Managed.Editor
{
    /// <summary>
    /// Text metrics from TextMeshPro itself, on a hidden throwaway object, so the layout
    /// solver sizes boxes with the exact font the prefab will use. Falls back to the
    /// character heuristic when no font is available (first import before fonts are baked).
    ///
    /// ONE PROBE, ONE CACHE, FOR THE WHOLE SESSION. A view measures every text once per
    /// language on every compile, and the same strings come back compile after compile; the
    /// measurements are kept in a static table keyed by font, text and size. The probe used to
    /// be created per measurer and never destroyed, which leaked one hidden object per compile.
    /// A font rebake keeps the asset's identity (the baker copies over the existing asset), so
    /// the cache is cleared explicitly by <see cref="InvalidateCache"/>.
    /// </summary>
    public sealed class AuiTextMeasurer : IAuiRichTextMeasurer, System.IDisposable
    {
        private readonly AuiFontSet _fonts;
        private readonly Typography _typography;
        private readonly TMP_FontAsset _defaultFont;
        public bool MeasuresRichText => true;
        private readonly AuiApproxTextMeasurer _approx = new AuiApproxTextMeasurer();
        private static TextMeshProUGUI _probe;
        private static bool _warned;
        private static readonly Dictionary<(int font,int material,float size,FontWeight weight,FontStyles style,float spacing,float line,bool rich,bool wrap,float width,string text),Vector2>
            Cache = new Dictionary<(int,int,float,FontWeight,FontStyles,float,float,bool,bool,float,string),Vector2>();
        private static int _hits, _misses;

        public AuiTextMeasurer(AuiSettings settings, string path=null, AuiCompileResult first=null, TMP_FontAsset defaultFont=null)
        {
            _fonts = settings != null ? settings.fontSet : null;
            _defaultFont=defaultFont;
            if(first!=null)_typography=new Typography(path,first,defaultFont);
        }

        internal static bool UsesTypography(AuiNode n,AuiResolvedStyle s,TMP_FontAsset font)
            =>font!=null||n.HasAttribute("font-asset")||s.Has("font-family")||s.Has("font-material")||s.Has("font-style")||s.Has("letter-spacing")||s.Has("line-spacing");

        public static float SafeLineHeight(TextMeshProUGUI tmp,string text=null)
            => Mathf.Ceil(Mathf.Max(tmp.GetPreferredValues("Mg",Mathf.Infinity,Mathf.Infinity).y,
                tmp.GetPreferredValues(text??tmp.text??"",Mathf.Infinity,Mathf.Infinity).y)+1f);

        public void Measure(AuiNode node,AuiResolvedStyle style,string text,float fontSize,int weight,float maxWidth,bool wrap,out float width,out float height)
            => MeasureCore(node,style,text,fontSize,weight,maxWidth,wrap,out width,out height);

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            AssemblyReloadEvents.beforeAssemblyReload += DisposeProbe;
            EditorApplication.quitting += DisposeProbe;
        }

        public static TMP_FontAsset FontFor(AuiFontSet set, int weight)
        {
            if (set != null)
            {
                TMP_FontAsset f = set.ForWeight(weight);
                if (f != null) return f;
            }
            // TMP_Settings.instance is null while TMP Essentials are missing or not yet loadable
            // (first import of a project); defaultFontAsset would throw instead of returning null.
            return TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
        }

        /// <summary>Drop every cached measurement; call after fonts are rebaked or reimported.</summary>
        public static void InvalidateCache()
        {
            Cache.Clear();
        }

        /// <summary>Cache hits and misses since the last reload, for the timing lines.</summary>
        public static string CacheStats
        {
            get { return _hits + " hit(s), " + _misses + " miss(es), " + Cache.Count + " cached"; }
        }

        public void Measure(string text, float fontSize, int weight, float maxWidth, bool wrap, out float width, out float height)
            => MeasureCore(null,null,text,fontSize,weight,maxWidth,wrap,out width,out height);

        private void MeasureCore(AuiNode node,AuiResolvedStyle style,string text,float fontSize,int weight,float maxWidth,bool wrap,out float width,out float height)
        {
            TMP_FontAsset font=FontFor(_fonts,weight);
            try
            {
                if (_probe == null)
                {
                    var go=new GameObject("AUI text probe",typeof(RectTransform),typeof(TextMeshProUGUI));
                    go.hideFlags=HideFlags.HideAndDontSave;_probe=go.GetComponent<TextMeshProUGUI>();
                }
                // Match the original prefab's physical font face and label settings.
                if(font==null&&_defaultFont==null&&_typography==null)
                    throw new System.InvalidOperationException("No TMP font; import TMP Essential Resources.");
                _probe.font=font;_probe.fontSharedMaterial=font!=null?font.material:null;
                _probe.fontWeight=FontWeight.Regular;_probe.fontStyle=FontStyles.Normal;
                _probe.fontSize=fontSize;_probe.enableAutoSizing=false;
                _probe.characterSpacing=0;_probe.lineSpacing=style!=null&&style.LineHeight>0?(style.LineHeight-1f)*100f:0;
                _probe.richText=node!=null&&node.Tag=="text"&&AuiAnalyzer.IsRichText(node);
                _probe.margin=Vector4.zero;_probe.enableWordWrapping=wrap;
                _probe.overflowMode=TextOverflowModes.Overflow;
                if(_typography!=null&&node!=null&&UsesTypography(node,style,_defaultFont))_typography.Apply(_probe,node,style);
                font=_probe.font;
                if(font==null)throw new System.InvalidOperationException("No TMP font; import TMP Essential Resources.");
                float mw=wrap&&maxWidth>0?maxWidth:0f;
                // Do not quantize wrap widths or conflate different typography settings.
                var key=(font.GetInstanceID(),_probe.fontSharedMaterial!=null?_probe.fontSharedMaterial.GetInstanceID():0,
                    fontSize,_probe.fontWeight,_probe.fontStyle,_probe.characterSpacing,_probe.lineSpacing,_probe.richText,wrap,mw,text??"");
                if(Cache.TryGetValue(key,out Vector2 cached)){_hits++;width=cached.x;height=cached.y;return;}
                _misses++;
                var value=_probe.GetPreferredValues(text??"",mw>0?mw:Mathf.Infinity,Mathf.Infinity);
                // TMP ellipsis uses exact fractional glyph extents. Round up in layout
                // units, independent of world scale; even an empty bound label reserves a line.
                // For an unwrapped label the actual string has already
                // been measured at infinite width. Reuse that result.
                value.y=!wrap?Mathf.Ceil(Mathf.Max(_probe.GetPreferredValues("Mg",Mathf.Infinity,Mathf.Infinity).y,value.y)+1f):Mathf.Ceil(value.y+1f);
                Cache[key]=value;width=value.x;height=value.y;
            }
            catch(System.Exception e)
            {
                if(!_warned){AuiLog.Warn("TMP measurement failed ("+e.Message+"); using the character heuristic.");_warned=true;}
                _approx.Measure(text,fontSize,weight,maxWidth,wrap,out width,out height);
                height=Mathf.Ceil(height+1f);
            }
        }

        private static void ReleaseProbe()
        {
            if (_probe != null) Object.DestroyImmediate(_probe.gameObject);
            _probe = null;
        }

        private static void DisposeProbe()
        {
            ReleaseProbe();
            // Only sweep historical leaked probes at editor shutdown/reload,
            // not during every custom typography import.
            foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.name == "AUI text probe" && (go.hideFlags & HideFlags.DontSave) != 0) Object.DestroyImmediate(go);
        }

        public void Dispose()
        {
            ReleaseProbe();
        }
    }
}
