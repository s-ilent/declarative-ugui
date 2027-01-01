// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Editor/Build/ImportedRuntimeBackend.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using Armagan.AUI.Core;
using DeclarativeUGUI.Editor;

namespace Armagan.AUI.Managed.Editor
{
    public sealed class ImportedRuntimeBackend : ViewRuntimeBackend
    {
        public override AuiRuntimeIntegration Integration => AuiRuntimeIntegration.Managed;
        internal static string Physical(string path)
        {
            if(File.Exists(path)) return Path.GetFullPath(path);
            var pkg=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            return pkg!=null ? Path.Combine(pkg.resolvedPath,path.Substring(pkg.assetPath.Length+1)) : Path.GetFullPath(path);
        }
        internal static string ScriptPath(string path,AuiCompileResult r) => Path.Combine(Path.GetDirectoryName(path)??"",(r.ViewName??Path.GetFileNameWithoutExtension(path))+".cs").Replace('\\','/');
        internal static AuiCompileResult Compile(string path,ViewImporter importer,out AuiSettings settings,out AuiWorkspace ws,Action<string> onRead=null,bool isolated=true)
        {
            settings=AuiEditorEnv.FindSettings();
            // Imports are isolated transactions; don't use stale workspace/language/asset caches.
            // File watchers already invalidate the workspace/language/theme when
            // needed. Preview may reuse unchanged child compiles within that scan.
            // Imports keep the original isolation contract.
            if(isolated)
            {
                AuiEditorEnv.InvalidateWorkspace("imported AUI source");
                AuiEditorEnv.ForgetAllCompiles();
                AuiPrefabBuilder.ClearSpriteCache();
            }
            string abs=Physical(path);
            ws=AuiEditorEnv.ScanFor(abs,settings);
            // Select typography after resolving this very document, before
            // measuring it. Previously a custom font caused a full second
            // parse, cascade, analysis, layout and codegen pass.
            AuiCompileResult result;
            AuiTextMeasurer customMetrics=null;
            var compileSettings=settings; // out parameter cannot be captured
            try
            {
                result=AuiEditorEnv.Compile(abs,settings,ws,onRead,runtimeMeasurer:importer==null?null:
                    (Func<AuiCompileResult,IAuiTextMeasurer>)(resolved=>
                    {
                        if(resolved.HasErrors)return null;
                        var font=importer.defaultFont;
                        if(!resolved.Doc.Nodes.Any(n=>AuiTextMeasurer.UsesTypography(n,resolved.Styles[n.Index],font)))return null;
                        return customMetrics=new AuiTextMeasurer(compileSettings,path,resolved,font);
                    }));
                if(customMetrics!=null)new Typography(path,result,importer.defaultFont).Validate();
            }
            finally{customMetrics?.Dispose();}
            if(!result.HasErrors && result.Doc?.Root!=null)
            {
                string layout=result.Doc.Root.Get("backend")??"baked";
                if(layout!="baked" && layout!="native") Error(result,result.Doc.Root,"DUI300","Runtime backend must be baked or native.");
                if(importer!=null && importer.output==ViewOutput.Component && result.Info.HasAttach) Error(result,result.Doc.Root,"DUI300","Player attachment requires World Canvas output.");
                foreach(var n in result.Doc.Nodes)
                {
                    // These are native-only extensions, not original AUI tags; never silently drop them.
                    if(layout!="native"&&(n.Tag=="scroll"||n.Tag=="prefab")) Error(result,n,"DUI301","Scroll and opaque prefab references require backend=\"native\".");
                    if(n.Tag=="rawimage"&&n.HasAttribute("src")&&AuthoringCompiler.Load<Texture>(path,n.Get("src"))==null)
                        Error(result,n,"DUI301","RawImage src must reference a local Texture or RenderTexture: "+n.Get("src"));
                    if(n.Tag=="prefab")
                    {
                        var ap=AuthoringCompiler.AssetPath(path,n.Get("src")); var prefab=ap!=null?AssetDatabase.LoadAssetAtPath<GameObject>(ap):null;
                        if(prefab==null||!(prefab.transform is RectTransform)||ap==path||AssetDatabase.GetDependencies(ap,true).Contains(path)) Error(result,n,"DUI301","Prefab reference must be a different, non-cyclic RectTransform asset.");
                    }
                    if(n.HasAttribute("clip")&&((n.Tag!="panel"&&n.Tag!="div")||(n.Get("clip")!="true"&&n.Get("clip")!="false")))
                        Error(result,n,"DUI301","Runtime clip must be true or false on a panel or div. Scrolls already clip their viewport.");
                    if(NativeMotion.UsesMotion(n)||NativeLifecycle.Uses(n,result.Styles[n.Index])) Error(result,n,"DUI301","Native presentation authoring attributes are available only in the editor-only backend. Use existing AUI runtime state styles instead.");
                    NativeAuthoring.ValidateFitGrid(result,n,true);
                    NativeAuthoring.ValidateStack(result,n,true);
                    if(layout=="native") ValidateNative(result,n);
                }
            }
            if(importer!=null&&importer.defaultFont==null&&AuiTextMeasurer.FontFor(settings!=null?settings.fontSet:null,400)==null)
                result.Diagnostics.Warning("DUI305","Default TMP font is unavailable. Import TMP Essential Resources or assign a default font; fallback metrics cannot qualify text rendering.",1,1,1);
            result.Diagnostics.Items.RemoveAll(d=>d.Code==AuiCodes.LiteralTextInTranslatedView||d.Code==AuiCodes.UnusedClass);
            return result;
        }
        internal static string ControllerSignature(AuiCompileResult r)
        {
            string line=r.GeneratedSource?.Split('\n').FirstOrDefault(x=>x.StartsWith(AuiCodegen.HeaderPrefix,StringComparison.Ordinal));
            return line==null?null:line.Substring(AuiCodegen.HeaderPrefix.Length).Trim();
        }
        internal static bool SourceMatches(string path,AuiCompileResult r)
        {
            string source=Physical(Path.ChangeExtension(ScriptPath(path,r),".g.cs"));
            return File.Exists(source)&&File.ReadAllText(source).Replace("\r\n","\n")==r.GeneratedSource.Replace("\r\n","\n");
        }
        internal static bool LoadedControllerMatches(string cs,string signature)
        {
            var script=AssetDatabase.LoadAssetAtPath<MonoScript>(cs);
            var type=script!=null?script.GetClass():null;
            var field=type?.GetField("AuiControllerSourceSignature");
            return type!=null&&typeof(AuiView).IsAssignableFrom(type)&&field!=null&&field.IsLiteral&&
                (field.GetRawConstantValue() as string)==signature;
        }
        static void Error(AuiCompileResult r,AuiNode n,string code,string message)=>r.Diagnostics.Error(code,message,n.Line,n.Column,n.Tag.Length+1);
        static void ValidateNative(AuiCompileResult r,AuiNode n)
        {
            var s=r.Styles[n.Index];
            // Pages occupy the group's content box simultaneously during crossfades.
            // Modals and their scrims remain out of root flow so the original runtime can
            // move them to the last sibling. Their RectTransforms are not layout-driven.
            bool page=n.Tag=="page", modal=n.Tag=="modal";
            bool edges=s.Top.IsSet||s.Right.IsSet||s.Bottom.IsSet||s.Left.IsSet;
            bool overlay=!modal&&!page&&(s.IsAbsolute||s.Anchor!="none");
            if(overlay&&!NativeTooltip.IsTooltip(n))
            {
                // These hosts have their own chrome, repeat, popup or template geometry.
                // Keep ordinary panel overlays independent of those special owners.
                string host=n.Parent?.Tag;
                if(host!="view"&&host!="panel"&&host!="div"&&host!="page"&&host!="modal")
                    Error(r,n,"DUI302","Native overlays require a view, panel, div, page or modal parent.");
                else if(n.Tag=="repeat"||n.Tag=="template"||n.Tag=="empty"||n.Tag=="option"||n.Tag=="tab")
                    Error(r,n,"DUI302","Place this structural element in a normal flow panel, not an overlay.");
                else NativeAuthoring.ValidateOverlay(r,n,s);
            }
            else if(!overlay&&!modal&&!page&&edges)
                Error(r,n,"DUI302","Edges require position:absolute or an anchor.");
            if(page&&(s.IsAbsolute||(s.Anchor!="fill"&&s.Anchor!="none")||edges||s.Width.IsSet||s.Height.IsSet||s.MinWidth.IsSet||s.MinHeight.IsSet||s.Grow!=0||s.Has("shrink")))
                Error(r,n,"DUI302","Native page roots fill their pages content box; set sizes and growth on the pages group or its flow children.");
            if(n.Tag=="pages"&&(s.Wrap||s.IsAbsolute||s.Anchor!="none"))
                Error(r,n,"DUI302","Native pages is a stacked host, not a wrapping or absolute flow.");
            if(modal&&(s.Anchor!="center"||edges||!NativeAuthoring.Fixed(s.Width)||!NativeAuthoring.Fixed(s.Height)||s.Width.Value<=0||s.Height.Value<=0||s.Grow!=0||s.Has("shrink")||
                (s.MinWidth.IsSet&&s.MinWidth.Value>s.Width.Value)||(s.MinHeight.IsSet&&s.MinHeight.Value>s.Height.Value)))
                Error(r,n,"DUI302","Native modals require anchor:center and positive fixed width/height, without edge or flex overrides.");
            bool parked=false;
            for(var p=n.Parent;p!=null;p=p.Parent) if(p.Tag=="template"){parked=true;break;}
            if(n.IsComponentTag)
            {
                var child=r.Info.NestedViews.FirstOrDefault(x=>x.Node==n);
                bool responsive=child!=null&&child.NativeLayout&&!parked;
                bool slotRoot=parked&&n.Parent!=null&&n.Parent.Tag=="template"&&n.Parent.HasAttribute("slot")&&!s.Width.IsSet&&!s.Height.IsSet;
                if(s.Anchor!="none"||s.IsAbsolute||edges)
                    Error(r,n,"DUI302","Nested runtime views participate in normal flow; put an overlay in a containing panel.");
                if(responsive)
                {
                    if(NativeAuthoring.MeasuresNestedContent(s)&&
                        (r.Info.RepeatContaining(n)!=null||NativeAuthoring.PercentFlowItem(r,n)||NativeAuthoring.WrapItem(r,n)))
                        Error(r,n,"DUI302","Explicit auto component dimensions require ordinary native flow outside repeats, pools, percentage partitions and grids.");
                    if((NativeAuthoring.Fixed(s.Width)&&s.Width.Value<=0)||(NativeAuthoring.Fixed(s.Height)&&s.Height.Value<=0))
                        Error(r,n,"DUI302","Native component dimensions must be positive, or auto.");
                }
                else
                {
                    bool fixedSize=NativeAuthoring.Fixed(s.Width)&&NativeAuthoring.Fixed(s.Height)&&s.Width.Value>0&&s.Height.Value>0;
                    if((!slotRoot&&!fixedSize)||s.Grow!=0||s.Number("shrink",0)!=0)
                        Error(r,n,"DUI302","Baked or parked nested views need fixed declared dimensions. Set backend=\"native\" on a non-parked child to allow auto size, grow and shrink.");
                    else if(!slotRoot&&child?.ChildInfo!=null&&fixedSize&&
                        (Math.Abs(s.Width.Value-child.ChildInfo.Width)>.01f||Math.Abs(s.Height.Value-child.ChildInfo.Height)>.01f))
                        Error(r,n,"DUI302","Fixed nested dimensions must match "+child.ViewName+" ("+child.ChildInfo.Width+" x "+child.ChildInfo.Height+").");
                }
            }
            bool percentFlow=NativeAuthoring.PercentFlowHost(r,n);
            if(percentFlow) NativeAuthoring.ValidatePercentFlow(r,n);
            else if(s.Justify=="space-between") NativeAuthoring.ValidateSpaceBetween(r,n,s);
            if(s.MinWidth.IsPercent||s.MinHeight.IsPercent)
                Error(r,n,"DUI302","Native runtime flow does not implement percentage min sizes.");
            if(!NativeAuthoring.PercentFlowItem(r,n)&&!NativeAuthoring.WrapItem(r,n)&&(NativeAuthoring.HasMargin(s)||(!overlay&&(s.Width.IsPercent||s.Height.IsPercent))))
                NativeAuthoring.ValidateFlowSlot(r,n,s);
            if(s.Has("shrink")&&s.Number("shrink",0)!=0&&s.Number("shrink",0)!=1)
                Error(r,n,"DUI302","Native shrink accepts 0 or 1.");
            bool capped=s.MaxWidth.IsSet||s.MaxHeight.IsSet;
            if(capped)
            {
                var parent=n.Parent==null?null:r.Styles[n.Parent.Index];
                var child=n.IsComponentTag?r.Info.NestedViews.FirstOrDefault(x=>x.Node==n):null;
                bool special=n.Parent==null||page||modal||overlay||parked||
                    n.Tag=="option"||n.Tag=="template"||
                    n.Parent.Tag=="button"||n.Parent.Tag=="toggle"||n.Parent.Tag=="tab"||n.Parent.Tag=="option"||
                    parent.Wrap||(n.IsComponentTag&&(child==null||!child.NativeLayout))||
                    (n.Parent.Tag=="repeat"&&NativeAuthoring.Flag(n.Parent,"virtual"))||
                    (n.Tag=="repeat"&&NativeAuthoring.Flag(n,"virtual"))||
                    (n.Tag=="scroll"&&n.Children.Any(x=>x.Tag=="repeat"&&NativeAuthoring.Flag(x,"virtual")));
                if(special)
                    Error(r,n,"DUI302","Native maximum sizes require an ordinary flow item, not fixed, parked, virtual, grid or popup geometry.");
                else NativeAuthoring.ValidateFlowSizing(r,n,s,parent,true);
            }
            if(parked)
            {
                // Template subtrees are prebuilt, never instantiated at runtime. Keep the
                // first native pass to ordinary flow content and fixed-size child views.
                if(!n.IsComponentTag&&n.Tag!="panel"&&n.Tag!="div"&&n.Tag!="text"&&n.Tag!="icon"&&n.Tag!="image"&&n.Tag!="rawimage"&&n.Tag!="spacer"&&n.Tag!="button")
                    Error(r,n,"DUI302","Native parked templates support flow panels, text, images, icons, spacers, buttons and fixed-size nested views; use baked for advanced controls in templates.");
                if(n.Parent.Tag=="template"&&(s.Anchor!="none"||s.IsAbsolute||s.IsDisplayNone))
                    Error(r,n,"DUI302","A native template instance root must participate in its destination's flow.");
            }
            if(n.Tag=="repeat"&&NativeAuthoring.Flag(n,"virtual")) ValidateVirtualRepeat(r,n,s);
            if(n.Tag=="select")
            {
                float rowHeight=0;
                int capacity=0;
                foreach(var option in n.Children)
                    if(option.Tag=="option") { capacity++; rowHeight=Mathf.Max(rowHeight,r.Layout[option.Index].Local.H); }
                if(rowHeight*capacity+8f>r.Info.Height-8f)
                    Error(r,n,"DUI302","Native select capacity is too tall for the authored view; reduce max or option height, or use a taller view.");
            }
            if(n.Tag=="scroll"&&n.Get("scrollbar","auto")!="auto"&&n.Get("scrollbar","auto")!="hidden")Error(r,n,"DUI302","scrollbar must be auto or hidden.");
            if(n.Tag=="scroll"&&(s.Wrap||s.Justify!="start"))Error(r,n,"DUI302","Native scroll requires a single non-wrapping row or column with justify:start.");
            if(n.Parent?.Tag=="scroll"&&r.Styles[n.Parent.Index].IsRow&&s.Grow>0)
                Error(r,n,"DUI302","Horizontal scroll children need intrinsic or explicit widths, not growth on the unbounded axis.");
            if(s.Wrap) NativeAuthoring.ValidateWrap(r,n,true);
            if(s.Has("offset")||s.Has("transition")&&s.Get("transition").Contains("offset"))
                Error(r,n,"DUI302","Position/scale styles conflict with native layout ownership. Use the baked solver.");
            // The original rule table can re-solve geometry at runtime, but Unity groups cannot read its geometry arrays.
            // Refuse any state-dependent or bound geometry in native mode rather than silently ignoring it.
            var geometry=new HashSet<string>{"width","height","min-width","min-height","max-width","max-height","padding","margin","gap","flex-direction","justify","align","grow","shrink","wrap","display","position","anchor","top","right","bottom","left","offset","font-size"};
            if(s.Bound.Keys.Any(geometry.Contains)) Error(r,n,"DUI302","Bound geometry requires the baked solver.");
            foreach(var sheet in r.Sheets)foreach(var rule in sheet.Rules)
                if(rule.Selectors.Any(sel=>sel.State!=null&&sel.Matches(n.Tag,n.Classes))&&rule.Declarations.Any(decl=>geometry.Contains(decl.Property)))
                    Error(r,n,"DUI302","State-dependent geometry requires the baked solver.");
        }
        // A virtual repeat has one vertical flow owner and one fixed pitch. Keep
        // ordinary repeats, templates and the original solver completely unchanged.
        static void ValidateVirtualRepeat(AuiCompileResult r,AuiNode n,AuiResolvedStyle s)
        {
            var repeat=r.Info.Repeats.FirstOrDefault(x=>x.Node==n);
            var parent=n.Parent;
            if(repeat==null||repeat.Template==null||parent==null||parent.Tag!="scroll"||parent.Children.Count!=1)
            {
                Error(r,n,"DUI306","A virtual repeat must be the sole child of a native scroll with one row template."); return;
            }
            for(var p=parent.Parent;p!=null;p=p.Parent)
                if(p.Tag=="template"||p.Tag=="repeat")
                    Error(r,n,"DUI306","Virtual repeats cannot be nested in repeated or parked instances.");
            var host=r.Styles[parent.Index];var row=r.Styles[repeat.Template.Index];
            if(host.IsRow||!NativeAuthoring.Fixed(host.Height)||host.Height.Value<=0||host.Grow!=0||host.Number("shrink",0)!=0||
                host.Align!="stretch"||host.Padding.Horizontal!=0||host.Padding.Vertical!=0||
                (host.MinHeight.IsSet&&host.MinHeight.Value>host.Height.Value))
                Error(r,parent,"DUI306","Virtual scroll requires a vertical column, fixed viewport height, zero padding, stretch alignment and no vertical flex.");
            if(s.IsRow||s.Wrap||s.Justify!="start"||s.Align!="stretch"||s.Grow!=0||s.Number("shrink",0)!=0||
                s.Height.IsSet||s.MinHeight.IsSet||s.Padding.Horizontal!=0||s.Padding.Vertical!=0||s.Gap<0||
                s.IsAbsolute||s.Anchor!="none"||s.IsDisplayNone)
                Error(r,n,"DUI306","Virtual repeat must be a start-aligned vertical flow with stretch alignment, zero padding, no height or flex override, and nonnegative gap.");
            var root=repeat.Template;
            if((root.Tag!="panel"&&root.Tag!="div")||!NativeAuthoring.Fixed(row.Height)||row.Height.Value<=0||
                row.Grow!=0||row.Number("shrink",0)!=0||row.Width.IsSet||row.IsAbsolute||row.Anchor!="none"||
                row.IsDisplayNone||root.HasAttribute("if")||NativeAuthoring.Flag(root,"hidden")||
                (row.MinHeight.IsSet&&row.MinHeight.Value>row.Height.Value))
                Error(r,root,"DUI306","Virtual rows must be visible stretch-width panels of fixed positive height without flex or conditional visibility.");
            else if(NativeAuthoring.Fixed(host.Height)&&repeat.Max<Math.Ceiling(host.Height.Value/(row.Height.Value+s.Gap))+2)
                Error(r,n,"DUI306","Repeat max must cover the fixed viewport plus two overscan rows.");
            // Only display/row selection in this first implementation. Stateful controls
            // need a separate focus and drag lifetime contract when a row changes identity.
            foreach(var child in r.Doc.Nodes)
            {
                bool inside=false;
                for(var p=child.Parent;p!=null;p=p.Parent) if(p==root){inside=true;break;}
                if(inside&&(child.IsComponentTag||!(child.Tag=="panel"||child.Tag=="div"||child.Tag=="text"||child.Tag=="icon"||
                    child.Tag=="image"||child.Tag=="rawimage"||child.Tag=="spacer")))
                    Error(r,child,"DUI306","Virtual rows support display content and repeat onselect, not independently interactive controls.");
            }
        }
        public override GameObject Import(AssetImportContext ctx,ViewImporter options,ViewSource metadata)
        {
            var deps=new HashSet<string>(StringComparer.Ordinal);
            var r=Compile(ctx.assetPath,options,out var settings,out var ws,p=>{var ap=AuiEditorEnv.AssetPath(p);if(ap!=null)deps.Add(ap);});
            metadata.diagnostics=r.Diagnostics.Items.Select(d=>ViewDiagnostic.From(d,ctx.assetPath)).ToArray();
            metadata.hasErrors=r.HasErrors;
            metadata.preparationKey=r.Hash??AuiCompiler.Sha1(metadata.source??"");
            metadata.controllerSignature=ControllerSignature(r);
            metadata.preparationPhase=r.HasErrors?"Markup or dependency errors":"Checking controller";
            metadata.bindings=r.Info?.Bindings.Select(x=>x.Type+" "+x.Name+" ("+x.Uses.Count+" use(s))").ToArray();
            metadata.handlers=r.Info?.Handlers.Select(x=>x.Signature).Distinct().ToArray();
            var dependencyPlan=AuthoringCompiler.CollectDependencies(ctx.assetPath,r,options.defaultFont);
            deps.UnionWith(dependencyPlan.Sources);
            // A source read is not necessarily an imported-object read.
            // Keep source invalidation (including absent assets and fallback
            // font/theme inputs), but declare artifact ordering only for
            // explicit asset references and the prepared program.
            var artifacts=new HashSet<string>(dependencyPlan.Explicit,StringComparer.Ordinal);
            artifacts.ExceptWith(dependencyPlan.Early);
            if(settings!=null)
            {
                deps.Add(AssetDatabase.GetAssetPath(settings));
                if(settings.fontSet!=null)
                {
                    string fontSet=AssetDatabase.GetAssetPath(settings.fontSet);deps.Add(fontSet);
                    foreach(var p in AssetDatabase.GetDependencies(fontSet,true))deps.Add(p);
                }
            }
            foreach(var nv in r.Info?.NestedViews??new List<AuiNestedView>())
                if(ws.Views.TryGetValue(nv.ViewName,out var cp))deps.Add(AuiEditorEnv.AssetPath(cp));
            foreach(var p in ws.IconPaths) { var ap=AuiEditorEnv.AssetPath(p); if(ap!=null)deps.Add(ap); }
            foreach(var p in AuiChrome.Dependencies())deps.Add(p);
            var tmpSettings=Resources.Load<TMPro.TMP_Settings>("TMP Settings");
            if(tmpSettings!=null)
            {
                string tmpPath=AssetDatabase.GetAssetPath(tmpSettings);
                if(!string.IsNullOrEmpty(tmpPath))
                {
                    deps.Add(tmpPath);
                    foreach(var p in AssetDatabase.GetDependencies(tmpPath,true))deps.Add(p);
                }
            }
            string cs=ScriptPath(ctx.assetPath,r), gen=Path.ChangeExtension(cs,".g.cs");
            deps.Add(cs);deps.Add(gen);
            deps.Add(AuiEditorEnv.PackageAssetRoot + "/Runtime/Shaders/AuiCircleMask.shader");
            metadata.dependencies=deps.Where(p=>!string.IsNullOrEmpty(p)&&p!=ctx.assetPath).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            foreach(string dep in metadata.dependencies)
            {
                ctx.DependsOnSourceAsset(dep);
                // Broad source tracking intentionally remains conservative for
                // fonts, icons, chrome and global TMP settings. Do not add a
                // blanket imported-artifact dependency on every one of them.
                if(!metadata.hasErrors&&artifacts.Contains(dep)&&
                    !dep.EndsWith(".auis",StringComparison.OrdinalIgnoreCase)&&
                    !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(dep,AssetPathToGUIDOptions.OnlyExistingAssets)))
                    ctx.DependsOnArtifact(dep);
            }
            if(metadata.hasErrors)return null;
            // Script compilation and Udon program creation are deliberately outside the import transaction.
            var script=AssetDatabase.LoadAssetAtPath<MonoScript>(cs);
            var type=script!=null?script.GetClass():null;
            bool current=SourceMatches(ctx.assetPath,r);
            bool loaded=LoadedControllerMatches(cs,metadata.controllerSignature);
            if(!current||!loaded)
            {
                metadata.preparationPhase=!current?"Generate controller":"Wait for C# compilation";
                metadata.diagnostics=metadata.diagnostics.Concat(new[]{new ViewDiagnostic{severity=AuiSeverity.Info,code="DUI304",file=ctx.assetPath,line=1,column=1,message=metadata.preparationPhase+". Preview does not require preparation."}}).ToArray();
                return null;
            }
            foreach(var nv in r.Info.NestedViews)
            {
                if(!ws.Views.TryGetValue(nv.ViewName,out var childSource)) continue;
                var childPath=AuiEditorEnv.AssetPath(childSource);
                if(childPath==ctx.assetPath) throw new InvalidOperationException("A view cannot nest itself: "+childPath);
                var childImporter=AssetImporter.GetAtPath(childPath) as ViewImporter;
                if(childImporter==null || !childImporter.auiRuntime || childImporter.output!=ViewOutput.Component || !ViewRuntimeBackend.Uses(childImporter,AuiRuntimeIntegration.Managed))
                    throw new InvalidOperationException("Nested view must use the same managed runtime and Component output: "+childPath);
                // A child can become Ready without its source changing
                // (controller/program preparation). Track the child artifact
                // at the point the parent actually attempts to consume it.
                ctx.DependsOnArtifact(childPath);
                if(AssetDatabase.LoadAssetAtPath<GameObject>(childPath)==null)
                {
                    metadata.preparationPhase="Waiting for nested view: "+childPath;
                    metadata.diagnostics=metadata.diagnostics.Concat(new[]{new ViewDiagnostic{severity=AuiSeverity.Info,code="DUI304",file=ctx.assetPath,line=1,column=1,message=metadata.preparationPhase}}).ToArray();
                    return null;
                }
            }
            var root=AuiPrefabBuilder.BuildImported(r,settings,ws,type,options,ctx);
            metadata.preparationPhase="Ready";
            metadata.diagnostics=r.Diagnostics.Items.Select(d=>ViewDiagnostic.From(d,ctx.assetPath)).ToArray();
            return root;
        }
        public override void Prepare(string assetPath) => AuiBuildQueue.RebuildOne(assetPath);
        public override string PreparationStatus(string assetPath) => AuiBuildQueue.Status(assetPath);
        public override bool PreparationFailed(string assetPath) => AuiBuildQueue.Failed(assetPath);
        public override void Preview(string assetPath)
        {
            AuiPreviewWindow.Open();
            AuiPreview.Start(Physical(assetPath));
        }
    }
}
