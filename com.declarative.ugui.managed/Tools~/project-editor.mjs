// SPDX-License-Identifier: MPL-2.0
export function projectEditor(path,source){
 let s=source.replace(/\r\n/g,"\n");
 const R=(a,b)=>{if(s.split(a).length!==2)throw Error(path+": changed seam "+a.slice(0,100));s=s.replace(a,b)};
 const C=(a,b,v="")=>{let i=s.indexOf(a),j=s.indexOf(b,i+a.length);if(i<0||j<0)throw Error(path+": missing seam "+a);s=s.slice(0,i)+v+s.slice(j)};
 R("namespace Armagan.AUI.Editor\n","namespace Armagan.AUI.Managed.Editor\n");
 s=s.replace(/^using (?:UdonSharp(?:Editor)?|VRC(?:\.[A-Za-z0-9_]+)+);\n/gm,"");
 if(path==="Editor/AuiEditorEnv.cs"){
  R('public const string PackageName = "com.declarative.ugui.vrchat";','public const string PackageName = "com.declarative.ugui.managed";');
  R('public const string DefaultSettingsPath = "Assets/AUI/AuiSettings.asset";','public const string DefaultSettingsPath = "Assets/AUI/ManagedAuiSettings.asset";');
  R('                Theme = Theme(ws, read),','                RuntimeTarget = AuiRuntimeTarget.Managed,\n                Theme = Theme(ws, read),');
 }
 if(path==="Editor/Build/AuiSourceWriter.cs"){
  R("string ns = AuiCodegenContext.Namespace;","string ns = AuiCodegenContext.ManagedNamespace;");
  R('            sb.Append("using VRC.SDKBase;\\n");   // VRCUrl, for a url input\'s onsubmit\n','');
  R('            sb.Append("using Armagan.AUI;\\n\\n");','            sb.Append("using Armagan.AUI.Managed;\\n\\n");');
 }
 if(path==="Editor/Build/AuiPrefabBuilder.cs"){
  R("            public AuiAttach Attach;\n","");
  R("            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(v);\n","");
  R('UnityEventTools.AddStringPersistentListener(scroll.onValueChanged,ub.SendCustomEvent,"_AuiVirtualScrollChanged");','UnityEventTools.AddVoidPersistentListener(scroll.onValueChanged,v._AuiVirtualScrollChanged);');
  C("                // Without VRCUiShape", "            }\n\n            // Content:",`                c.View = root.GetComponent(type) as AuiView;
                if (c.View == null) c.View = (AuiView)root.AddComponent(type);
`);
  R('Shader.Find("AUI/CircleMask")','Shader.Find("AUI/Managed/CircleMask")');
  R('(AuiColorPicker)UdonSharpUndo.AddComponent(go, typeof(AuiColorPicker))','go.AddComponent<AuiColorPicker>()');
  R("            var ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(picker);\n","");
  R('PointerEvents(row.gameObject, ub, "_R" + i);','PointerEvents(row.gameObject, picker, "_R" + i);');
  R('UnityEventTools.AddStringPersistentListener(row.onValueChanged, ub.SendCustomEvent, "_Moved");','UnityEventTools.AddVoidPersistentListener(row.onValueChanged, picker._Moved);');
  R('PointerEvents(hueSlider.gameObject, ub, "_HueEnter");','PointerEvents(hueSlider.gameObject, picker, "_HueEnter");');
  R('UnityEventTools.AddStringPersistentListener(hueSlider.onValueChanged, ub.SendCustomEvent, "_Moved");','UnityEventTools.AddVoidPersistentListener(hueSlider.onValueChanged, picker._Moved);');
  R("VRC.Udon.UdonBehaviour ub, string enter","AuiColorPicker picker, string enter");
  R("UnityEventTools.AddStringPersistentListener(entry.callback, ub.SendCustomEvent, pair.m);","WireManaged(entry.callback, picker, pair.m);");
  R("inst.GetComponent<VRCUiShape>(), inst.GetComponent<BoxCollider>(), ","");
  C("            // Its attach goes with them","            var child = inst.GetComponent<AuiView>();");
  R("                child.attach = null;\n","");
  R("(AuiSignal)UdonSharpUndo.AddComponent(go, typeof(AuiSignal))","go.AddComponent<AuiSignal>()");
  C("            var ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(sig);","        private static void AddSignal",`            WireManaged(ev, sig, method);
        }

        // Persistent void listener, including UnityEvent<T>: no closure survives import.
        private static void WireManaged(UnityEngine.Events.UnityEventBase ev, Component target, string method)
        {
            var action = (UnityEngine.Events.UnityAction)System.Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction), target, method);
            UnityEventTools.AddVoidPersistentListener(ev, action);
        }

`);
  // EventTrigger implements every pointer/drag/scroll interface even when only
  // enter/exit/down/up listeners are registered. On managed list rows that prevents
  // Unity's event routing from ever reaching the enclosing ScrollRect.
  C("            if (!pointer) return;\n            var trigger = go.AddComponent<EventTrigger>();","        // ================================================================ tables",`            sig.pointerEvents = pointer;
        }

`);
  C("            // ---- <view attach>:","            // ---- cascade tables");
  C("                foreach (UdonSharpBehaviour ub", "            }\n        }\n\n        private static string HierarchyPath");
  C("            AuiView v = c.View;\n            AuiProgramAssets.ApplySyncMode", "\n    }\n}",`            AuiView v = c.View;
            EditorUtility.SetDirty(v);
            foreach (AuiSignal sig in c.Signals) if (sig != null) EditorUtility.SetDirty(sig);
            foreach (AuiColorPicker picker in c.ColorPickers) if (picker != null) EditorUtility.SetDirty(picker);
            foreach (Selectable sel in root.GetComponentsInChildren<Selectable>(true))
            {
                var nav = sel.navigation; nav.mode = Navigation.Mode.None; sel.navigation = nav;
            }
            var serialized = new SerializedObject(v);
            var objects = serialized.FindProperty("elemObjects");
            if (objects == null || objects.arraySize != c.N)
                throw new System.InvalidOperationException("Managed element table did not serialize.");
            foreach (var signal in c.Signals)
                if (signal == null || signal.view != v)
                    throw new System.InvalidOperationException("Managed signal table is incomplete.");
            AuditComponents(root);
        }
`);
 }
 if(path==="Editor/Build/ImportedRuntimeBackend.cs"){
  R("    public sealed class ImportedRuntimeBackend : ViewRuntimeBackend\n    {","    public sealed class ImportedRuntimeBackend : ViewRuntimeBackend\n    {\n        public override AuiRuntimeIntegration Integration => AuiRuntimeIntegration.Managed;");
  R('string cs=ScriptPath(ctx.assetPath,r), gen=Path.ChangeExtension(cs,".g.cs"), program=Path.ChangeExtension(cs,".asset");','string cs=ScriptPath(ctx.assetPath,r), gen=Path.ChangeExtension(cs,".g.cs");');
  R("deps.Add(cs);deps.Add(gen);deps.Add(program);","deps.Add(cs);deps.Add(gen);\n            deps.Add(AuiEditorEnv.PackageAssetRoot + \"/Runtime/Shaders/AuiCircleMask.shader\");");
  C("            var asset=AuiProgramAssets.Find(cs);","            bool current=SourceMatches");
  R("            bool compiled=AuiProgramAssets.MatchesController(asset,metadata.controllerSignature);\n","");
  R("if(!current||!loaded||!compiled)","if(!current||!loaded)");
  R('metadata.preparationPhase=!current?"Generate controller":!loaded?"Wait for C# compilation":"Prepare Udon program";','metadata.preparationPhase=!current?"Generate controller":"Wait for C# compilation";');
  R("ViewRuntimeBackend.Uses(childImporter,AuiRuntimeIntegration.VRChat)","ViewRuntimeBackend.Uses(childImporter,AuiRuntimeIntegration.Managed)");
  R("Nested view must enable AUI Runtime and Component output: ","Nested view must use the same managed runtime and Component output: ");
 }
 if(path==="Editor/Build/RuntimeBuildQueue.cs"){
  s=s.replace(/DUI\.AuiRuntime\./g,"DUI.ManagedAuiRuntime.");
  R('        public static int UdonBatches => SessionState.GetInt(Prefix+"UdonBatches",0);\n',"");
  R('ViewRuntimeBackend.Uses(AssetImporter.GetAtPath(p) as ViewImporter,AuiRuntimeIntegration.VRChat)','ViewRuntimeBackend.Uses(AssetImporter.GetAtPath(p) as ViewImporter,AuiRuntimeIntegration.Managed)');
  s=s.replace(/^ {12}AuiProgramAssets\.ForgetPrograms\(\);\n/m,"");
  C("                bool compile=AuiProgramAssets.EnsurePackageRuntime();","                // Child views before parents.",`                // Managed MonoBehaviours use the loaded assembly directly.
`);
  R("bool current=!compile&&!rebuiltChild","bool current=!rebuiltChild");
  R('+" ms; Udon "+(compile?udonMs+" ms (batch)":"skipped")+"; import "+','+" ms; import "+');
 }
 if(path==="Editor/Build/AuiLanguageTableBuilder.cs"){
  R("            AuiProgramAssets.EnsurePackageRuntime();\n","");
  R("(AuiLanguageService)UdonSharpUndo.AddComponent(go, typeof(AuiLanguageService))","go.AddComponent<AuiLanguageService>()");
  C("        private static string _staleWarnedFor", "        private static bool Same(");
  R("            WarnIfFontsStale(settings, ws);\n","");
  R("            AuiProgramAssets.ApplySyncMode(svc);\n","");
  R("            UdonSharpEditorUtility.CopyProxyToUdon(svc);\n","");
  R('        public static void Rebuild()','        [MenuItem("AUI Managed/Rebuild Language Table")]\n        public static void Rebuild()');
  R('public const string ObjectName = "AUI Language Service";','public const string ObjectName = "AUI Managed Language Service";');
 }
 if(path==="Editor/Build/AuiBuildReport.cs")s=s.replace(/"AUI\.LastDrain"/g,'"AUI.Managed.LastDrain"');
 if(path.startsWith("Editor/Preview/")){
  s=s.replace(/"AUI\.Preview\./g,'"AUI.Managed.Preview.').replace(/"AUI Preview/g,'"AUI Managed Preview').replace(/"AUI\/Preview"/g,'"AUI Managed/Preview"');
 }
 if(path==="Editor/Importers/AuiIconImportSettings.cs")s=s.replace('"AUI/Reimport Icons"','"AUI Managed/Reimport Icons"');
 const nonComments=s.split("\n").filter(x=>!x.trim().startsWith("//")).join("\n");
 if(/\b(?:UdonSharpUndo|UdonSharpEditorUtility|UdonSharpBehaviour|VRCUiShape|AuiProgramAssets|VRC\.Udon|AuiAttach)\b/.test(nonComments))throw Error(path+": SDK seam remains");
 return "// SPDX-License-Identifier: MPL-2.0\n// Generated from com.declarative.ugui.vrchat/"+path+" by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.\n"+s;
}
