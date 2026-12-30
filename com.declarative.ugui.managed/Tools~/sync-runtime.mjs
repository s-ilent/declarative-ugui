// SPDX-License-Identifier: MPL-2.0
// Run from any working directory. Canonical files are the original AUI runtime.
import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";
import { fileURLToPath } from "node:url";
import { projectEditor } from "./project-editor.mjs";
function projectSource(path,source){
 if(path.startsWith("Editor/"))return projectEditor(path,source);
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
  if(path==="Runtime/AuiSignal.cs"){
   s=replace(s,"using UnityEngine;\n","using UnityEngine;\nusing UnityEngine.EventSystems;\n");
   s=cut(s,"    /// <summary>","    public class AuiSignal",`    /// <summary>Forwards native uGUI events into the shared AUI signal dispatcher.
    /// Button and slider events remain persistent; pointer state uses only the four
    /// relevant interfaces so a parent ScrollRect can receive scroll and drag events.
    /// Existing imported EventTrigger listeners continue to work until reimport.</summary>
`);
   s=replace(s,"public class AuiSignal : MonoBehaviour","public class AuiSignal : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler");
   s=replace(s,"        [HideInInspector] public int id;\n",`        [HideInInspector] public int id;
        [HideInInspector] public bool pointerEvents;

        public void OnPointerEnter(PointerEventData eventData) { if (pointerEvents) _Enter(); }
        public void OnPointerExit(PointerEventData eventData) { if (pointerEvents) _Exit(); }
        public void OnPointerDown(PointerEventData eventData) { if (pointerEvents) _Down(); }
        public void OnPointerUp(PointerEventData eventData) { if (pointerEvents) _Up(); }
`);
  }
  if(path.startsWith("Runtime/AuiView")){
   if(/\bVRCTweenHandle\b/.test(s))s="using LitMotion;\n"+s;
   s=s.replace(/\bVRCTweenHandle\b/g,"MotionHandle").replace(/\bVRCTweenEase\b/g,"AuiManagedEase").replace(/\bVRCTween\./g,"_motion.").replace(/\.Kill\(\)/g,".TryCancel()");
   s=s.replace(/SendCustomEventDelayedSeconds\(nameof\((\w+)\), /g,"AuiManagedScheduler.Seconds(this, $1, ").replace(/SendCustomEventDelayedFrames\(nameof\((\w+)\), /g,"AuiManagedScheduler.Frames(this, $1, ");
  }
  if(path==="Runtime/AuiView.cs"){
   // Invalidate edit transactions before a physical slot changes identity.
   s=replace(s,"                if (remapped || (!on && go.activeSelf)) ResetPointerStatesUnder(elem);","                if (remapped || (!on && go.activeSelf))\n                {\n                    if (inputPanel != null) inputPanel.InvalidateRange(this, elem, repeatStride[repeat]);\n                    ResetPointerStatesUnder(elem);\n                }");
   s=replace(s,"            _inputValue[e] = value;\n","            if (_inputValue[e] != value && inputPanel != null) inputPanel.InvalidateRange(this, e, 1);\n            _inputValue[e] = value;\n");
   s=replace(s,"            SetFlowActive(elem,on);\n","            if (!on && inputPanel != null) inputPanel.InvalidateSubtree(this, elemObjects[elem]);\n            SetFlowActive(elem,on);\n");
   s=replace(s,"            _disabled[id] = !on;\n","            if (!on && inputPanel != null) inputPanel.InvalidateRange(this, sigElem[id], 1);\n            _disabled[id] = !on;\n");
   s=replace(s,"            _visible = false;\n            CloseSelect();","            _visible = false;\n            if (inputPanel != null) inputPanel.InvalidateRange(this, 0, elemObjects.Length);\n            CloseSelect();");
   s=replace(s,'GameObject.Find("AUI Language Service")','GameObject.Find("AUI Managed Language Service")');
   s=replace(s,'GameObject.Find("AUI Input Panel")','GameObject.Find("AUI Managed Input Panel")');
   s=replace(s,"            if (inputPanel == null) return;\n","            if (inputPanel == null) inputPanel = AuiInputPanel.Resolve(this);\n            if (inputPanel == null) return;\n");
   s=replace(s,"        private bool _tweensCached, _tweensOk;","        private readonly AuiManagedMotion _motion = new AuiManagedMotion();");
   s=replace(s,`        /// <summary>&lt;view attach&gt;: the sibling that moves this view's root with the player, null when the markup has no attach (BuilderVersion 21).</summary>
        [HideInInspector] public AuiAttach attach;
`,"");
   s=s.replace(/^.*if \(attach != null\) attach\._OnView(?:Shown|Hidden)\(\);\n/gm,"");
   s=cut(s,"        // ================================================================ attach\n","        public void Toggle()\n");
   s=s.replace(/^.*The VRCUrl a url input submitted.*\n.*public VRCUrl inputResultUrl;\n/gm,"");
   s=s.replace(/^.*The last VRCUrl each url input submitted.*\n.*private VRCUrl\[\] _inputUrl;\n/gm,"");
   s=replace(s,"            _inputUrl = new VRCUrl[n];\n","");
   s=cut(s,"        private bool Tweens()\n","        // ================================================================ visibility",`        private bool Tweens() { return !_reducedMotion && _startDone && Application.isPlaying; }

`);
   s=cut(s,"        /// <summary>The VRCUrl a url input last submitted","        /// <summary>\n        /// Arm the keyboard panel");
   s=replace(s,"            if (InputType(e) == INPUT_URL) inputPanel.OpenUrl(InputUrlSeed(e, _inputUrl[e]), this, e);\n            else inputPanel.OpenTextMax","            inputPanel.OpenTextMax");
   s=cut(s,"        /// <summary>AuiInputPanel's url submit:","        /// <summary>Whether a submitted raw text value");
   s=replace(s,`            if (content != null) _motion.KillAllTweens(content);
            KillViewTweens();`,`            if (content != null) _motion.KillAllTweens(content);
            KillViewTweens();
            _motion.CancelAll();
            AuiManagedScheduler.Cancel(this);`);
  }
  if(path==="Runtime/AuiView.Modal.cs"){
   s=replace(s,"            int end = elemSubtreeEnd[root];\n","            int end = elemSubtreeEnd[root];\n            if (inputPanel != null) inputPanel.InvalidateRange(this, root, end - root);\n");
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
   s=replace(s,"using UnityEngine.UI;\n","using UnityEngine.UI;\nusing UnityEngine.EventSystems;\n");
   s=cut(s,"    /// <summary>","    public class AuiColorPicker",`    /// <summary>Managed pointer adapter for the canonical AUI HSV picker.
    /// The view receives the same live/final colour events as the original runtime.
    /// Older serialized slider-based instances retain their original event methods.</summary>
`);
   s=replace(s,"public class AuiColorPicker : MonoBehaviour","public class AuiColorPicker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler");
   s=replace(s,`            // The hover dot needs a ray only the desktop crosshair gives exactly.
            VRCPlayerApi local = Networking.LocalPlayer;
            enabled = local != null && local.IsValid() && !local.IsUserInVR();`,"");
   s=replace(s,`            if (!_painted) Paint();
            HideHover();
            enabled = false;`,`            if (!_painted) Paint();
            HideHover();
            if (!NativePointer) enabled = false;`);
   s=replace(s,"            if (!on) HideHover();","            if (!on) { _nativePointer = int.MinValue; HideHover(); }");
   s=cut(s,"        // ================================================================ desktop hover dot","        // ================================================================ paint","        // Managed uGUI supplies exact coordinates, including the camera for world-space\n        // canvases. The legacy slider path remains callable on older imported instances.\n        private int _nativePointer = int.MinValue;\n        private bool NativePointer => rows == null || rows.Length == 0;\n\n        private bool CanPoint()\n        {\n            return NativePointer && interactable && isActiveAndEnabled &&\n                view != null && view.IsVisible();\n        }\n\n        private bool Coordinates(RectTransform rect, PointerEventData data, Camera camera, out Vector2 uv)\n        {\n            uv = Vector2.zero;\n            if (rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, camera, out var local))\n                return false;\n            var bounds = rect.rect;\n            if (bounds.width <= 0f || bounds.height <= 0f) return false;\n            uv = new Vector2((local.x - bounds.xMin) / bounds.width, (local.y - bounds.yMin) / bounds.height);\n            return true;\n        }\n\n        private bool InsideUV(Vector2 uv)\n        {\n            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;\n        }\n\n        private int PartAt(PointerEventData data, Camera camera, out Vector2 uv)\n        {\n            if (Coordinates(square, data, camera, out uv) && InsideUV(uv)) return PART_SQUARE;\n            if (Coordinates(hueBar, data, camera, out uv) && InsideUV(uv)) return PART_HUE;\n            return PART_NONE;\n        }\n\n        private void ShowHover(int part, Vector2 uv)\n        {\n            if (squareHover != null)\n            {\n                squareHover.gameObject.SetActive(part == PART_SQUARE);\n                if (part == PART_SQUARE) PositionMarker(squareHover, new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y)));\n            }\n            if (hueHover != null)\n            {\n                hueHover.gameObject.SetActive(part == PART_HUE);\n                if (part == PART_HUE) PositionMarker(hueHover, new Vector2(.5f, Mathf.Clamp01(uv.y)));\n            }\n        }\n\n        private void UpdateHover(PointerEventData data)\n        {\n            if (!CanPoint()) { HideHover(); return; }\n            if (_dragging) return;\n            int part = PartAt(data, data.enterEventCamera, out var uv);\n            ShowHover(part, uv);\n        }\n\n        public void OnPointerEnter(PointerEventData data) { if (NativePointer) UpdateHover(data); }\n        public void OnPointerMove(PointerEventData data) { if (NativePointer) UpdateHover(data); }\n        public void OnPointerExit(PointerEventData data) { if (NativePointer && !_dragging) HideHover(); }\n\n        public void OnInitializePotentialDrag(PointerEventData data)\n        {\n            if (NativePointer && _dragging && data.pointerId == _nativePointer) data.useDragThreshold = false;\n        }\n\n        public void OnPointerDown(PointerEventData data)\n        {\n            if (!CanPoint() || _dragging || data.button != PointerEventData.InputButton.Left) return;\n            int part = PartAt(data, data.pressEventCamera, out var uv);\n            if (part == PART_NONE) return;\n            _dragging = true;\n            _dragPart = part;\n            _nativePointer = data.pointerId;\n            ApplyPointer(part, uv);\n            Report(false);\n        }\n\n        private void ApplyPointer(int part, Vector2 uv)\n        {\n            if (part == PART_HUE) _h = Mathf.Clamp(uv.y, 0f, .9999f);\n            else if (part == PART_SQUARE)\n            {\n                _s = Mathf.Clamp01(uv.x);\n                _v = minValue + Mathf.Clamp01(uv.y) * (1f - minValue);\n            }\n            Paint();\n            ShowHover(part, uv);\n        }\n\n        private bool SampleDrag(PointerEventData data)\n        {\n            var rect = _dragPart == PART_SQUARE ? square : hueBar;\n            if (!Coordinates(rect, data, data.pressEventCamera, out var uv)) return false;\n            ApplyPointer(_dragPart, uv);\n            return true;\n        }\n\n        public void OnDrag(PointerEventData data)\n        {\n            if (!NativePointer || !_dragging || data.pointerId != _nativePointer) return;\n            if (!CanPoint()) { ClearNativeDrag(); return; }\n            if (SampleDrag(data) && GetColor() != _lastReported) Report(false);\n        }\n\n        public void OnPointerUp(PointerEventData data)\n        {\n            if (!NativePointer || !_dragging || data.pointerId != _nativePointer) return;\n            if (!CanPoint()) { ClearNativeDrag(); return; }\n            SampleDrag(data);\n            ClearNativeDrag();\n            UpdateHover(data);\n            Report(true);\n        }\n\n        private void ClearNativeDrag()\n        {\n            _dragging = false;\n            _nativePointer = int.MinValue;\n            HideHover();\n        }\n\n        private void OnDisable()\n        {\n            if (NativePointer) ClearNativeDrag();\n        }\n\n        private static void PositionMarker(RectTransform marker, Vector2 uv)\n        {\n            // Normalized anchors keep selection and hover aligned on responsive resize.\n            marker.anchorMin = marker.anchorMax = uv;\n            marker.anchoredPosition = Vector2.zero;\n        }\n\n");
   s=cut(s,"        private void PaintHover()","        private void HideHover()");
   s=s.replace(/        \/\/ Desktop hover dot: where the head ray lands, in each part's local space\.\n        private bool _haveHit;\n        private int _hitPart;\n        private Vector2 _squareLocal, _hueLocal;\n\n/,"");
   s=replace(s,`                Rect r = square.rect;
                float f = minValue >= 1f ? 1f : (_v - minValue) / (1f - minValue);
                squareCursor.anchoredPosition = new Vector2(r.xMin + _s * r.width, r.yMin + Mathf.Clamp01(f) * r.height);`,`                float f = minValue >= 1f ? 1f : (_v - minValue) / (1f - minValue);
                PositionMarker(squareCursor, new Vector2(_s, Mathf.Clamp01(f)));`);
   s=replace(s,`                Rect r = hueBar.rect;
                hueCursor.anchoredPosition = new Vector2(0f, r.yMin + _h * r.height);`,"                PositionMarker(hueCursor, new Vector2(.5f, _h));");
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
  "Tests/Editor/AuiModalTests.cs",
  "Runtime/AuiSettings.cs",
  "Editor/AuiEditorEnv.cs",
  "Editor/Diagnostics/AuiLog.cs",
  "Editor/Resolve/AuiTextMeasurer.cs",
  "Editor/Build/AuiSourceWriter.cs",
  "Editor/Build/AuiPrefabBuilder.cs",
  "Editor/Build/ImportedRuntimeBackend.cs",
  "Editor/Build/RuntimeBuildQueue.cs",
  "Editor/Build/AuiLanguageTableBuilder.cs",
  "Editor/Build/AuiBuildReport.cs",
  "Editor/Preview/AuiPreview.cs",
  "Editor/Preview/AuiPreviewRoot.cs",
  "Editor/Preview/AuiPreviewWindow.cs",
  "Editor/Importers/AuiIconImportSettings.cs"
];
// Shared text assets and example controllers are projected too. The metadata is
// package-local (different Unity GUIDs); source attribution follows the original file.
paths.push(...[
  "Icons/LICENSE-Lucide.txt",
  "Icons/arrow-up-down.svg",
  "Icons/bookmark-filled.svg",
  "Icons/bookmark.svg",
  "Icons/check.svg",
  "Icons/chevron-down.svg",
  "Icons/chevron-left.svg",
  "Icons/chevron-right.svg",
  "Icons/chevron-up.svg",
  "Icons/chevrons-left.svg",
  "Icons/chevrons-right.svg",
  "Icons/circle-question-mark.svg",
  "Icons/clock.svg",
  "Icons/discord.svg",
  "Icons/download.svg",
  "Icons/external-link.svg",
  "Icons/eye.svg",
  "Icons/folder-open.svg",
  "Icons/globe.svg",
  "Icons/hard-drive.svg",
  "Icons/headset.svg",
  "Icons/heart-filled.svg",
  "Icons/heart.svg",
  "Icons/house.svg",
  "Icons/info.svg",
  "Icons/layout-grid.svg",
  "Icons/library-big.svg",
  "Icons/lock.svg",
  "Icons/monitor.svg",
  "Icons/pencil.svg",
  "Icons/plus.svg",
  "Icons/refresh-cw.svg",
  "Icons/search.svg",
  "Icons/shirt.svg",
  "Icons/shopping-bag.svg",
  "Icons/sliders-horizontal.svg",
  "Icons/smartphone.svg",
  "Icons/sparkles.svg",
  "Icons/tag.svg",
  "Icons/trash-2.svg",
  "Icons/triangle-alert.svg",
  "Icons/user.svg",
  "Icons/users.svg",
  "Icons/wand-sparkles.svg",
  "Icons/x.svg",
  "Icons/zap.svg",
  "Runtime/Shaders/AuiCircleMask.shader",
  "Samples~/Demo/ManagedAudioRack.aui",
  "Samples~/Demo/ManagedAudioRack.cs.txt",
  "Samples~/Demo/ManagedChannelStrip.aui",
  "Samples~/Demo/ManagedChannelStrip.cs.txt",
  "Samples~/Demo/ManagedLibraryDemo.aui",
  "Samples~/Demo/ManagedLibraryDemo.cs.txt",
  "Samples~/Demo/ManagedSignalDeskDemo.aui",
  "Samples~/Demo/ManagedSignalDeskDemo.cs.txt",
  "Samples~/Demo/SignalDeskAudio/FirstLight.wav",
  "Samples~/Demo/SignalDeskAudio/HarbourLines.wav",
  "Samples~/Demo/SignalDeskAudio/Afterimage.wav",
  "Samples~/Demo/ManagedMixerDemo.aui",
  "Samples~/Demo/ManagedMixerDemo.cs.txt",
  "Samples~/Demo/ManagedVirtualListDemo.aui",
  "Samples~/Demo/ManagedVirtualListDemo.cs.txt",
  "Samples~/Demo/Showcase.auis",
  "Theme/Default.auis",
  "lang/en.json",
  "lang/ja.json",
  "lang/tr.json"
]);
const assets = new Set(["Icons/LICENSE-Lucide.txt","Icons/arrow-up-down.svg","Icons/bookmark-filled.svg","Icons/bookmark.svg","Icons/check.svg","Icons/chevron-down.svg","Icons/chevron-left.svg","Icons/chevron-right.svg","Icons/chevron-up.svg","Icons/chevrons-left.svg","Icons/chevrons-right.svg","Icons/circle-question-mark.svg","Icons/clock.svg","Icons/discord.svg","Icons/download.svg","Icons/external-link.svg","Icons/eye.svg","Icons/folder-open.svg","Icons/globe.svg","Icons/hard-drive.svg","Icons/headset.svg","Icons/heart-filled.svg","Icons/heart.svg","Icons/house.svg","Icons/info.svg","Icons/layout-grid.svg","Icons/library-big.svg","Icons/lock.svg","Icons/monitor.svg","Icons/pencil.svg","Icons/plus.svg","Icons/refresh-cw.svg","Icons/search.svg","Icons/shirt.svg","Icons/shopping-bag.svg","Icons/sliders-horizontal.svg","Icons/smartphone.svg","Icons/sparkles.svg","Icons/tag.svg","Icons/trash-2.svg","Icons/triangle-alert.svg","Icons/user.svg","Icons/users.svg","Icons/wand-sparkles.svg","Icons/x.svg","Icons/zap.svg","Runtime/Shaders/AuiCircleMask.shader","Samples~/Demo/ManagedAudioRack.aui","Samples~/Demo/ManagedAudioRack.cs.txt","Samples~/Demo/ManagedChannelStrip.aui","Samples~/Demo/ManagedChannelStrip.cs.txt","Samples~/Demo/ManagedLibraryDemo.aui","Samples~/Demo/ManagedLibraryDemo.cs.txt","Samples~/Demo/ManagedSignalDeskDemo.aui","Samples~/Demo/ManagedSignalDeskDemo.cs.txt","Samples~/Demo/SignalDeskAudio/FirstLight.wav","Samples~/Demo/SignalDeskAudio/HarbourLines.wav","Samples~/Demo/SignalDeskAudio/Afterimage.wav","Samples~/Demo/ManagedMixerDemo.aui","Samples~/Demo/ManagedMixerDemo.cs.txt","Samples~/Demo/ManagedVirtualListDemo.aui","Samples~/Demo/ManagedVirtualListDemo.cs.txt","Samples~/Demo/Showcase.auis","Theme/Default.auis","lang/en.json","lang/ja.json","lang/tr.json"]);
const sampleNames = {"ManagedMixerDemo":"NativeRuntimeDemo","ManagedLibraryDemo":"NativeLibraryDemo","ManagedSignalDeskDemo":"SignalDeskDemo","ManagedVirtualListDemo":"NativeVirtualListDemo","ManagedAudioRack":"NativeAudioRack","ManagedChannelStrip":"NativeChannelStrip"};
function sourceRelative(relative) {
    if (!relative.startsWith("Samples~/Demo/")) return relative;
    let file = relative.slice("Samples~/Demo/".length);
    for (const [managed, original] of Object.entries(sampleNames)) file = file.replace(managed, original);
    return "Samples~/Demo/Views/Gallery/" + file;
}
function projectAsset(relative, source) {
    if (relative === "Runtime/Shaders/AuiCircleMask.shader")
        return source.replace('Shader "AUI/CircleMask"', 'Shader "AUI/Managed/CircleMask"');
    if (relative.startsWith("Samples~/Demo/")) {
        for (const [managed, original] of Object.entries(sampleNames)) source = source.replaceAll(original, managed);
        if (relative.endsWith(".cs.txt")) source = source.replaceAll("Armagan.AUI", "Armagan.AUI.Managed");
    }
    return source;
}
const checking = process.argv.includes("--check");
const mapFile = path.join(target, "Licenses~/SOURCE-MAP.tsv");
const map = new Map(fs.readFileSync(mapFile, "utf8").replace(/\r\n/g, "\n").trimEnd().split("\n").map(line => [line.split("\t")[0], line]));
const upstream = new Map(fs.readFileSync(path.join(canonical, "Licenses~/SOURCE-MAP.tsv"), "utf8").replace(/\r\n/g, "\n").trimEnd().split("\n").map(line => [line.split("\t")[0], line.split("\t")]));
const dirty = [];
for (const relative of paths) {
    const sourcePath = sourceRelative(relative);
    const binary = relative.endsWith(".wav");
    const source = binary ? fs.readFileSync(path.join(canonical, sourcePath)) : fs.readFileSync(path.join(canonical, sourcePath), "utf8");
    const output = binary ? source : assets.has(relative) ? projectAsset(relative, source) : projectSource(relative, source);
    const filename = path.join(target, relative);
    if (!fs.existsSync(filename) || (binary ? !fs.readFileSync(filename).equals(output) : fs.readFileSync(filename, "utf8").replace(/\r\n/g, "\n") !== output)) {
        dirty.push(relative);
        if (!checking) { fs.mkdirSync(path.dirname(filename), {recursive:true}); fs.writeFileSync(filename, output); }
    }
    const original = upstream.get(sourcePath);
    if (!original) throw Error("Missing original attribution: " + relative);
    const line = [relative, original[1], assets.has(relative) && output === source ? original[2] : "modified", original[3], crypto.createHash("sha256").update(output).digest("hex")].join("\t");
    if (map.get(relative) !== line) { dirty.push("attribution: " + relative); map.set(relative, line); }
}
if (dirty.length && checking) { console.error(dirty.join("\n")); process.exit(1); }
if (dirty.length) {
    const header = map.get("package_path");
    map.delete("package_path");
    fs.writeFileSync(mapFile, header + "\n" + [...map.values()].sort().join("\n") + "\n");
}
console.log((checking ? "Checked " : "Synchronized ") + paths.length + " managed projections.");
