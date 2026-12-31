// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Collections.Generic;
using Armagan.AUI.Core;
using UnityEditor;
using UnityEngine;
using TMPro;

namespace DeclarativeUGUI.Editor
{
    public static class AuthoringCompiler
    {
        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static string AssetPath(string source, string reference)
        {
            if (string.IsNullOrWhiteSpace(reference)||reference.Contains("://")) return null;
            try
            {
            reference = reference.Replace('\\','/');
            if (reference.StartsWith("Assets/", StringComparison.Ordinal) || reference.StartsWith("Packages/", StringComparison.Ordinal))
                reference = Path.Combine(ProjectRoot, reference);
            else if (!Path.IsPathRooted(reference)) reference = Path.Combine(ProjectRoot, Path.GetDirectoryName(source) ?? "", reference);
            string full = Path.GetFullPath(reference).Replace('\\','/');
            string prefix = ProjectRoot.Replace('\\','/').TrimEnd('/') + "/";
            if (!full.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string rel = full.Substring(prefix.Length);
            return rel.StartsWith("Assets/",StringComparison.Ordinal) || rel.StartsWith("Packages/",StringComparison.Ordinal) ? rel : null;
            }
            catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
        }
        static string Read(string path)
        {
            string asset = AssetPath("Assets/_", path);
            if (asset == null) return null;
            if (File.Exists(path)) return File.ReadAllText(path);
            if (asset.StartsWith("Packages/", StringComparison.Ordinal))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
                if (package != null)
                {
                    string resolved = Path.Combine(package.resolvedPath, asset.Substring(package.assetPath.Length + 1));
                    if (File.Exists(resolved)) return File.ReadAllText(resolved);
                }
            }
            return null;
        }
        public static string ReadSource(string path) => Read(Path.Combine(ProjectRoot,path)) ?? throw new FileNotFoundException("Cannot read view source",path);
        public static AuiCompileResult Compile(string path, string text, IAuiTextMeasurer measurer = null,bool deferLayout=false)
        {
            string absolute = Path.Combine(ProjectRoot, path);
            return AuiCompiler.Compile(text, absolute, new AuiCompileOptions { AuthoringOnly = true, ReadFile = Read, Measurer = measurer, DeferAuthoringLayout=deferLayout });
        }
        // Source-only discovery: Unity's scheduling callback cannot load imported objects.
        public static IEnumerable<string> EarlyArtifactDependencies(string path,string text)
        {
            var doc=AuiParser.Parse(text,path);
            AuiTemplateExpander.Expand(doc,new AuiDiagnosticBag(path));
            return EarlyArtifactDependencies(path,doc);
        }
        static IEnumerable<string> EarlyArtifactDependencies(string path,AuiMarkupDocument doc)
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var n in doc.Nodes)
            {
                // Prefabs and audio can appear in the same refresh as their view.
                // Keep .aui cycle detection in normal validation.
                foreach(var reference in new[]{n.Tag=="prefab"?n.Get("src"):null,n.Get("click-sound")})
                {
                    var asset=AssetPath(path,reference);
                    if(asset!=null&&!asset.EndsWith(".aui",StringComparison.OrdinalIgnoreCase)&&
                        !asset.Equals(path,StringComparison.OrdinalIgnoreCase)&&seen.Add(asset))yield return asset;
                }
            }
        }

        // Import-local snapshot. Explicit references win over fallback references.
        public sealed class DependencyPlan
        {
            public readonly HashSet<string> Sources = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Explicit = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Early = new HashSet<string>(StringComparer.Ordinal);
            internal void Add(string asset,bool explicitReference)
            {
                if(string.IsNullOrEmpty(asset))return;
                Sources.Add(asset);
                if(explicitReference)Explicit.Add(asset);
            }
        }

        public static DependencyPlan CollectDependencies(string path,AuiCompileResult r,TMP_FontAsset defaultFont=null,bool includeImplicitTypography=true)
        {
            var plan=new DependencyPlan();
            // Cache both successful and failed lookups for this compile only.
            var references=new Dictionary<string,string>(StringComparer.Ordinal);
            string Resolve(string reference)
            {
                if(string.IsNullOrEmpty(reference))return null;
                if(!references.TryGetValue(reference,out var asset))
                    references[reference]=asset=AssetPath(path,reference);
                return asset;
            }
            var backgrounds=new Dictionary<string,string>(StringComparer.Ordinal);
            void Background(string reference)
            {
                if(string.IsNullOrEmpty(reference))return;
                if(!backgrounds.TryGetValue(reference,out var asset))
                {
                    var sprite=LoadBackgroundSprite(path,reference);
                    backgrounds[reference]=asset=sprite!=null?AssetDatabase.GetAssetPath(sprite):Resolve(reference);
                }
                plan.Add(asset,true);
            }
            foreach(var d in r.Dependencies)plan.Add(Resolve(d),true);
            if(r.Doc==null)return plan;
            // Reuse the already-expanded document instead of reparsing markup.
            foreach(var dep in EarlyArtifactDependencies(path,r.Doc))plan.Early.Add(dep);
            foreach(var n in r.Doc.Nodes)
            {
                var style=r.Styles!=null&&n.Index>=0&&n.Index<r.Styles.Length?r.Styles[n.Index]:null;
                foreach(var reference in new[]{n.Get("src"),n.Get("font-asset"),n.Get("material"),n.Get("click-sound"),style?.Background.Material})
                    plan.Add(Resolve(reference),true);
                if(NativeMotion.HasFrames(n))foreach(var frame in NativeMotion.Frames(n))plan.Add(Resolve(frame),true);
                if(style!=null)
                {
                    Background(style.Background.Sprite);
                    foreach(var state in style.States.Values)
                        if(state.TryGetValue("background",out var value)&&AuiBackground.TryParse(value,out var bg))Background(bg.Sprite);
                }
            }
            foreach(var entry in new Typography(path,r,defaultFont).DependencyEntries(includeImplicitTypography))
                plan.Add(entry.path,entry.explicitReference);
            return plan;
        }

        // Preserve the public enumeration used by both optional integrations.
        public static IEnumerable<string> Dependencies(string path,AuiCompileResult r,TMP_FontAsset defaultFont=null,bool includeImplicitTypography=true)
            =>CollectDependencies(path,r,defaultFont,includeImplicitTypography).Sources;

        public static T Load<T>(string source,string reference) where T : UnityEngine.Object
        {
            var path = AssetPath(source,reference);
            if (path == null) return null;
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
        public static Sprite LoadSprite(string source,string reference) => Load<Sprite>(source,reference);
        public static Sprite LoadBackgroundSprite(string source,string reference)
        {
            var local=LoadSprite(source,reference);
            if(local!=null)return local;
            return !string.IsNullOrEmpty(reference)&&System.Text.RegularExpressions.Regex.IsMatch(reference,"^[A-Za-z0-9_]+$")?AuiChrome.LoadSprite(reference):null;
        }
        public static void ValidateAssets(string source, AuiCompileResult r,TMP_FontAsset defaultFont=null)
        {
            if (r.HasErrors) return;
            new Typography(source,r,defaultFont).Validate();
            foreach (var n in r.Doc.Nodes)
            {
                var s = r.Styles[n.Index];
                if(NativeMotion.HasFrames(n))foreach(var frame in NativeMotion.Frames(n))
                    if(LoadSprite(source,frame)==null)Fail(r,n,"Sequence sprite not found: "+frame);
                if (n.Tag == "rawimage" && Load<Texture>(source,n.Get("src")) == null) Fail(r,n,"Texture not found: " + n.Get("src"));
                if (n.Tag == "image" && LoadSprite(source,n.Get("src")) == null) Fail(r,n,"Sprite not found: " + n.Get("src"));
                if (n.Tag == "prefab")
                {
                    var prefab = Load<GameObject>(source,n.Get("src"));
                    string path = AssetPath(source,n.Get("src"));
                    if (path == null)
                        Fail(r,n,"Prefab src must resolve to an Assets/ or Packages/ path: " + n.Get("src"));
                    else if (string.Equals(path,source,StringComparison.OrdinalIgnoreCase))
                        Fail(r,n,"Prefab src cannot reference its own view: " + path);
                    else if (prefab == null)
                        Fail(r,n,"Prefab asset could not be loaded: " + path + ". Ensure the source is present and has imported successfully.");
                    else if (!(prefab.transform is RectTransform) || prefab.transform.parent != null)
                        Fail(r,n,"Prefab src must have a RectTransform root: " + path);
                    // Imported GameObject assets (.aui included) may be reported as NotAPrefab
                    // by PrefabUtility during a ScriptedImporter import. For these known
                    // source types, a loaded main GameObject with a RectTransform is sufficient.
                    else if (!path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase) &&
                             !path.EndsWith(".aui",StringComparison.OrdinalIgnoreCase) &&
                             PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.NotAPrefab)
                        Fail(r,n,"Prefab src is not a supported prefab asset: " + path);
                    else if (Array.IndexOf(AssetDatabase.GetDependencies(path,true), source) >= 0)
                        Fail(r,n,"Nested prefab would introduce a dependency cycle: " + path);
                }
                if(n.HasAttribute("click-sound")&&Load<AudioClip>(source,n.Get("click-sound"))==null) Fail(r,n,"Click sound not found: "+n.Get("click-sound"));
                if (n.HasAttribute("material") && Load<Material>(source,n.Get("material")) == null) Fail(r,n,"Material not found: " + n.Get("material"));
                if (s.Background.Sprite != null && LoadBackgroundSprite(source,s.Background.Sprite) == null) Fail(r,n,"Background sprite not found: " + s.Background.Sprite);
                if (s.Background.Material != null && Load<Material>(source,s.Background.Material) == null) Fail(r,n,"Background material not found: " + s.Background.Material);
                foreach(var state in s.States)
                    if(state.Value.TryGetValue("background",out var value)&&AuiBackground.TryParse(value,out var bg)&&bg.Sprite!=null&&LoadBackgroundSprite(source,bg.Sprite)==null)
                        Fail(r,n,"Background sprite for :"+state.Key+" not found: "+bg.Sprite);
            }
        }
        static void Fail(AuiCompileResult r,AuiNode n,string message) => r.Diagnostics.Error("DUI100",message,n.Line,n.Column,n.Tag.Length+1);
    }
}
