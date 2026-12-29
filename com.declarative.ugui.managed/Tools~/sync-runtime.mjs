// SPDX-License-Identifier: MPL-2.0
// Run from any working directory. Canonical files are the original AUI runtime.
import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";
import { fileURLToPath } from "node:url";
function projectSource(path,source){
 const replace=(s,a,b)=>{if(s.split(a).length!==2)throw Error(path+": changed platform seam "+a.slice(0,120));return s.replace(a,b)};
 const cut=(s,a,b,v="")=>{let i=s.indexOf(a),j=s.indexOf(b,i+a.length);if(i<0||j<0)throw Error(path+": missing platform seam "+a);return s.slice(0,i)+v+s.slice(j)};
 let s=source.replace(/\r\n/g,"\n");
 if(path.startsWith("Tests/")){
  s=replace(s,"namespace Armagan.AUI.Tests","namespace Armagan.AUI.Managed.Tests");
  s=s.replace(/UdonSolverMatchesCore/g,"ManagedSolverMatchesCore");
  s=s.replace(/^\s*Set\(v, "_tweens(?:Cached|Ok)", true\);\n/gm,"\n");
  s=s.replace(/new AuiCompileOptions\s*\{/g,m=>m+"\n                RuntimeTarget = AuiRuntimeTarget.Managed,");
 }else{
  s=s.replace(/^using (?:UdonSharp|VRC(?:\.[A-Za-z0-9_]+)+);\n/gm,"");
  s=replace(s,"namespace Armagan.AUI\n","namespace Armagan.AUI.Managed\n");
  s=s.replace(/^    \[UdonBehaviourSyncMode\(BehaviourSyncMode.None\)\]\n/gm,"").replace(/: UdonSharpBehaviour\b/g,": MonoBehaviour");
  if(path.startsWith("Runtime/AuiView")){
   if(/\bVRCTweenHandle\b/.test(s))s="using LitMotion;\n"+s;
   s=s.replace(/\bVRCTweenHandle\b/g,"MotionHandle").replace(/\bVRCTweenEase\b/g,"AuiManagedEase").replace(/\bVRCTween\./g,"_motion.").replace(/\.Kill\(\)/g,".TryCancel()");
   s=s.replace(/SendCustomEventDelayedSeconds\(nameof\((\w+)\), /g,"AuiManagedScheduler.Seconds(this, $1, ").replace(/SendCustomEventDelayedFrames\(nameof\((\w+)\), /g,"AuiManagedScheduler.Frames(this, $1, ");
  }
  if(path==="Runtime/AuiView.cs"){
   s=replace(s,"        private bool _tweensCached, _tweensOk;","        private readonly AuiManagedMotion _motion = new AuiManagedMotion();");
   s=replace(s,`        /// <summary>&lt;view attach&gt;: the sibling that moves this view's root with the player, null when the markup has no attach (BuilderVersion 21).</summary>
        [HideInInspector] public AuiAttach attach;
`,"");
   s=s.replace(/^.*if \(attach != null\) attach\._OnView(?:Shown|Hidden)\(\);\n/gm,"");
   s=cut(s,"        // ================================================================ attach\n","        public void Toggle()\n");
   s=s.replace(/^.*The VRCUrl a url input submitted.*\n.*public VRCUrl inputResultUrl;\n/gm,"");
   s=s.replace(/^.*The last VRCUrl each url input submitted.*\n.*private VRCUrl\[\] _inputUrl;\n/gm,"");
   s=replace(s,"            _inputUrl = new VRCUrl[n];\n","");
   s=cut(s,"        private bool Tweens()\n","        // ================================================================ visibility",`        private bool Tweens() { return _startDone && Application.isPlaying; }

`);
   s=cut(s,"        /// <summary>The VRCUrl a url input last submitted","        /// <summary>\n        /// Arm the keyboard panel");
   s=replace(s,"            if (InputType(e) == INPUT_URL) inputPanel.OpenUrl(InputUrlSeed(e, _inputUrl[e]), this, e);\n            else inputPanel.OpenTextMax","            inputPanel.OpenTextMax");
   s=cut(s,"        /// <summary>AuiInputPanel's url submit:","        /// <summary>Shows a bound value");
   s=replace(s,`            if (content != null) _motion.KillAllTweens(content);
            KillViewTweens();`,`            if (content != null) _motion.KillAllTweens(content);
            KillViewTweens();
            _motion.CancelAll();
            AuiManagedScheduler.Cancel(this);`);
  }
  if(path==="Runtime/AuiLanguageService.cs"){
   s=cut(s,"    /// <summary>\n","    public class AuiLanguageService",`    /// <summary>Original AUI language table, fallback and global style-variable service.
    /// Ordinary Unity uses the current UI culture and application-local PlayerPrefs.</summary>
`);
   for(const field of ["_restored","_pendingSave","_tweensOk","_probeDone"])s=replace(s,"        private bool "+field+";\n","");
   s=replace(s,`            if (_restored) PlayerData.SetString(PD_KEY, langCodes[index]);
            else _pendingSave = true;`,`            PlayerPrefs.SetString(PD_KEY, langCodes[index]);`);
   s=replace(s,`            if (_restored) PlayerData.SetString(PD_KEY, "");
            Apply(ResolveIndex(VRCPlayerApi.GetCurrentLanguage()));`,`            PlayerPrefs.DeleteKey(PD_KEY);
            Apply(ResolveIndex(System.Globalization.CultureInfo.CurrentUICulture.Name));`);
   s=replace(s,'_views[i].SendCustomEvent("_Retranslate")','_views[i]._Retranslate()');
   s=cut(s,"            // NOT VRCPlayerApi.GetCurrentLanguage() here:","        private int ResolveIndex",`            _lang = ResolveIndex(System.Globalization.CultureInfo.CurrentUICulture.Name);
            string saved = PlayerPrefs.GetString(PD_KEY, "");
            for (int i = 0; i < langCodes.Length; i++)
                if (langCodes[i] == saved) { _lang = i; _userChosen = true; break; }
        }

`);
   s=cut(s,"        public override void OnLanguageChanged","        public override void OnPlayerRestored",`        public void OnLanguageChanged(string language)
        {
            if (_userChosen) return;
            EnsureInit();
            Apply(ResolveIndex(language));
        }

`);
   const end=s.indexOf("        public override void OnPlayerRestored");
   if(end<0)throw Error("Missing player restore seam");
   s=s.slice(0,end)+`        private void Start() { EnsureInit(); }
    }
}
`;
  }
  if(path==="Runtime/AuiColorPicker.cs"){
   s=replace(s,`            // The hover dot needs a ray only the desktop crosshair gives exactly.
            VRCPlayerApi local = Networking.LocalPlayer;
            enabled = local != null && local.IsValid() && !local.IsUserInVR();`,`            // Native pointer hover presentation is a separate adapter; retain the
            // original slider-driven HSV interaction without sampling a VR player ray.`);
   s=cut(s,"        // ================================================================ desktop hover dot","        // ================================================================ paint");
   s=cut(s,"        private void PaintHover()","        private void HideHover()");
   s=s.replace(/        \/\/ Desktop hover dot: where the head ray lands, in each part's local space\.\n        private bool _haveHit;\n        private int _hitPart;\n        private Vector2 _squareLocal, _hueLocal;\n\n/,"");
  }
 }
 const code=s.split("\n").filter(l=>!l.trim().startsWith("//")).join("\n");
 if(/\b(?:VRCUrl|VRCPlayerApi|UdonSharpBehaviour|UdonBehaviourSyncMode|PlayerData|VRCTweenHandle|VRCTweenEase|VRCTween|SendCustomEventDelayedSeconds|SendCustomEventDelayedFrames|Networking\.LocalPlayer)\b/.test(code))throw Error(path+": SDK reference remains");
 return "// SPDX-License-Identifier: MPL-2.0\n// Generated from com.declarative.ugui.vrchat/"+path+" by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.\n"+s;
}

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const canonical = path.join(root, "com.declarative.ugui.vrchat");
const target = path.join(root, "com.declarative.ugui.managed");
const paths = [
  "Runtime/AuiView.cs",
  "Runtime/AuiView.Create.cs",
  "Runtime/AuiView.Elements.cs",
  "Runtime/AuiView.Layout.cs",
  "Runtime/AuiView.Modal.cs",
  "Runtime/AuiView.Styles.cs",
  "Runtime/AuiView.Variables.cs",
  "Runtime/AuiSignal.cs",
  "Runtime/AuiFontSet.cs",
  "Runtime/AuiLanguageService.cs",
  "Runtime/AuiColorPicker.cs",
  "Tests/Editor/AuiLayoutParityTests.cs",
  "Tests/Editor/AuiModalTests.cs"
];
const checking = process.argv.includes("--check");
const mapFile = path.join(target, "Licenses~/SOURCE-MAP.tsv");
const map = new Map(fs.readFileSync(mapFile, "utf8").replace(/\r\n/g, "\n").trimEnd().split("\n").map(line => [line.split("\t")[0], line]));
const upstream = new Map(fs.readFileSync(path.join(canonical, "Licenses~/SOURCE-MAP.tsv"), "utf8").replace(/\r\n/g, "\n").trimEnd().split("\n").map(line => [line.split("\t")[0], line.split("\t")]));
const dirty = [];
for (const relative of paths) {
    const output = projectSource(relative, fs.readFileSync(path.join(canonical, relative), "utf8"));
    const filename = path.join(target, relative);
    if (!fs.existsSync(filename) || fs.readFileSync(filename, "utf8").replace(/\r\n/g, "\n") !== output) {
        dirty.push(relative);
        if (!checking) { fs.mkdirSync(path.dirname(filename), {recursive:true}); fs.writeFileSync(filename, output); }
    }
    const original = upstream.get(relative);
    if (!original) throw Error("Missing original attribution: " + relative);
    const line = [relative, original[1], "modified", original[3], crypto.createHash("sha256").update(output).digest("hex")].join("\t");
    if (map.get(relative) !== line) { dirty.push("attribution: " + relative); map.set(relative, line); }
}
if (dirty.length && checking) { console.error(dirty.join("\n")); process.exit(1); }
if (dirty.length) {
    const header = map.get("package_path");
    map.delete("package_path");
    fs.writeFileSync(mapFile, header + "\n" + [...map.values()].sort().join("\n") + "\n");
}
console.log((checking ? "Checked " : "Synchronized ") + paths.length + " managed projections.");
