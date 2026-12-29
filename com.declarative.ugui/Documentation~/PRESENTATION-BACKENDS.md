# Presentation backend qualification and performance comparison

## Design boundaries

`backend="native"|"baked"` remains a layout decision; `presentationBackend` is an importer setting for lifecycle and multi-target state/sequence animation. `NativeLifecycle.Build` produces resolved tracks once at import. The Animator baker consumes the same schedule as the VRCTween and LitMotion adapters. The latter use actual library API calls rather than per-frame script interpolation. Native Selectable transitions are still preferred for simple state feedback. Preview.13 lowers state/sequence motion through the same selected backend. The Animator implementation remains the default; alternative backends read native SpriteSwap state tokens with a single view-wide LateUpdate scan.

The sample's 19 lifecycle alpha targets, 12 entry scale targets and one completion timer mean at most 32 newly created entry handles for the tween paths. Stagger delays playback, not creation: handles are currently created in the same call. They complete and are discarded; there is no steady-state Update callback on either lifecycle driver. The Animator path has one view-level Animator with sampled curves, which may still evaluate while idle. The exact crossover cannot be known from these component counts. VRCTween uses DOTween within SDK; LitMotion uses Burst/job-oriented scheduling plus native binding. Both still incur CanvasGroup/Transform changes and associated uGUI work. Animator uses unscaled time; LitMotion uses the normal scaled-time scheduler and VRCTween SDK timing; compare at timeScale=1. Do not compare backend performance with different animations.

## Reproducible benchmark in Unity 2022.3

1. Import ArrivalGuide from the base package. Duplicate source + stylesheet into separate test directories so changing output/backend does not invalidate existing instances. Select Animator on one, VRCTween in a VRChat project on another, LitMotion in an ordinary Unity project on a third. Keep world scale, camera, resolution, sprite import settings, fonts and scene lighting identical. Compile the VRChat program through the inspector.
2. Verify all eleven categories, title, footer and sheet animate in; click Close and confirm exit then no uGUI hits. Reopen by `Enter` or the matching Animator trigger. Disable/re-enable during playback; tween handles should be cancelled and a new enter run. Compare at the same sample times with screen capture; test overlapping close/open calls. Validate different UI scales and Canvas resizing. For VRChat use supported UI raycasting components; test actual build & test, not only the editor proxy.
3. Measure isolated scene runs with 1, 10 and 50 visible views, then 1, 10 and 50 simultaneous entrances/exits. Record idle main-thread CPU, transition CPU peak/p95, allocation per transition, GC spikes, Canvas.BuildBatch / UI rebuild costs, draw calls and GPU frame timing. Also measure staggered *creation* if peak spikes are unacceptable. Use a warm-up and several repeats, and compare only within the same Unity/runtime environment; don't treat editor vs VRChat client numbers as equivalent. Native Animator vs VRCTween must be compared in the same SDK client. Native Animator vs LitMotion in the same non-VRC player. No backend speedup has been measured here.
4. Run the base EditMode lifecycle compiler/clip/sample tests, LitMotion Editor and PlayMode tests, and optional VRChat import test after program preparation. Run real client tests for the Udon heap and playback. Check subasset identity and no generated view sidecars. Record versions and actual logs.

References for native backend APIs:
- VRCTween SDK: https://creators.vrchat.com/worlds/udon/vrctween/ and https://creators.vrchat.com/worlds/udon/vrctween/tween-types/
- LitMotion 2.0.2: https://github.com/annulusgames/LitMotion/tree/v2.0.2 and https://annulusgames.github.io/LitMotion/articles/en/binding.html

## Preview.13 — state motion comparison

Use MotionGuide for a pure state workload and InteractiveGuide for the combined workload. Expected components per MotionGuide: 11 Animators vs one state driver and 11 zero-area state signal Images; InteractiveGuide: 12 Animators vs two drivers (state + lifecycle) and 11 signals. These are expected generated counts, not a runtime measurement. The state driver scans each animated Button and its signal once per frame; it walks only the changed owner's target rows, compares the current property, cancels prior handles and dispatches library interpolation. Frame rows are checked separately; inactive sequences skip sprite writes, active frames use scaled elapsed time. No custom interpolation loop, but scanning/Udon native-call overhead remains. One transparent 1×1 texture and four Sprite state tokens are imported subassets shared per view.

In a graphics-enabled Unity 2022.3 project, reimport each sample using the selected backend. Verify normal/hover/pressed/selected/disabled appearance, repeated rapid hover/release, selection, programmatic Button.interactable and ancestor CanvasGroup gate changes, disabled/re-enabled views, mixed state and lifecycle animation, and base sprite restoration. Verify nested scroll drag remains functional (no EventTrigger). Run adapter import tests including native pointer signals and stable subasset IDs; run LitMotion runtime tests including interrupted tweens and timed sprite advancement. For VRChat prepare both Udon programs, check the backing heap arrays and test actual client UI; the SDK exposure of Image.overrideSprite and Selectable.IsInteractable has not been confirmed by a Udon compiler in this environment. Keep source dimensions and art constant.

Profile idle views, one continuously hovered button, rapid movement between buttons, multiple active image sequences and simultaneous lifecycle transitions separately. Capture main thread, Udon script time, Canvas rebuilds, GPU and allocations; test 1/10/50 views and the same interaction schedule. Compare with Animator in the *same* client/player. The extra signal Image is zero-area/transparent/non-raycast/ignored by layout; it may still incur native UI bookkeeping. Measure whether avoiding idle Animators outweighs this and the state scan. No speedup is asserted.

## Contextual popup placement

The optional VRCTween and LitMotion modal adapters support a trigger-relative popup with one external opening button. For example:

```xml
<button id="relatedTopics" open-modal="related">Related topics</button>
<modal id="related" modal-presentation="popup" popup-side="right" popup-gap="8"
       enabled="false" dismissable="true" style="width: 210; height: 174">
  <button id="done" close-modal="related">Back</button>
</modal>
```

Choose below, above, left or right. The gap is in view-local layout units (0–128, default 6). Do not specify position, anchor, edges or flex sizing on an anchored popup. The driver measures the trigger's four corners in the view's coordinate system when opening, flips toward the opposite side if there is more room, and clamps the final fixed-size rectangle to the view. Oversized overlays retain authored size. The transparent backdrop intercepts outside clicks; the underlying groups remain gated until closing finishes. Animator still uses explicitly authored popup offsets. LitMotion also hands focus to the first navigable popup control when opening and restores the prior control when closing if another control has not claimed focus. VRCTween does not force selection or capture locomotion inputs.

ContextGuide is an original-art composition based on the shared chrome and related-topic menu of BasicGuide. It includes retained chapter controls, crossfading pages, a tooltip and a contextual overlay. It uses the manual Animator-compatible offset. To test anchoring, first choose LitMotion or VRCTween on the importer, then add `popup-side="right" popup-gap="8"` to the modal and remove `position: absolute; left: 224; top: 142;` from its style. Test with both wide and narrow view dimensions, at normal and scaled/rotated world-canvas transforms. Reopen after resizing or moving the trigger. The checked-in placement and focus tests are regression fixtures, not evidence of a completed Unity or client run.

### PlayOnline comparison

The original help/basis/pm01.pml includes basis/in01.pml, uses the 640×480 shared chrome, and places a separate illustration, text and menu on layered sheets. The menu include explicitly defines a base menu, second-level multi-links and third-level multi-links. help/in02.pml separates the 198×49 animated icon artwork from the transparent clickable hit region, links mouseover to sprite sequence selection, and gives individual entries focus/cancel and tooltip instructions. help/basis/qa01.pml uses a dynamic select to switch scrollable question sheets, opens a separate answer sheet with inline question imagery, and restores the selected question's focus when dismissed.

For a local comparison, run Tools~/pml-reference/make_pml_reference.py with the original PNG and ANG ZIPs and `--context` to create BasicGuide and ContextGuide copies using the original chrome/menu art. Keep that generated directory out of the public package. Existing public assets remain original artwork. ContextGuide exercises one overlay only: it is not a reconstruction of the full cascading menu tree. The benchmark still needs multi-level sibling overlays, cancellation and scoped directional focus, tooltip delay/viewport placement, dynamic Q&A binding, and optional sound events. Compare actual view screenshots, authoring size, interaction coverage, draw calls and CPU/GPU costs before making parity or performance claims.

## Cascading overlays (tween backends)

Multiple native overlays can be siblings at the view root. A single opening button identifies each overlay's parent: a button outside the overlays opens a root menu; a button inside another overlay opens its submenu. Each submenu uses `modal-presentation="popup"` with `popup-side`. Every overlay in a multi-overlay view starts closed; the compiler rejects cyclic chains. A root overlay may be a manually placed dialog or popup. Animator retains the single manual-overlay path.

Only the active branch is visible. A child takes the parent's input gate while leaving its artwork visible; the child's own full-view transparent shield dismisses only that child. The page remains gated until the root menu closes. Opening a sibling after returning to its parent is supported. The tween drivers stay event-driven; no per-frame stack polling is added. Programmatic ancestor closes while a child owns the gate are ignored. LitMotion returns focus to the opener when focus is still owned by the overlay. VRCTween does not capture the player's movement inputs.

`CascadeGuide.aui.txt` is the original-art, three-level contextual sample based on the structure of `help/basis/in01.pml`: Controls → Input devices → Keyboard, with Navigation as a sibling branch. Duplicate ContextGuide.aui, select LitMotion or VRCTween in its importer, then replace the duplicate's contents with the template. The text extension avoids a failed default Animator import in projects without optional tween packages. It retains shared chrome, chapter crossfades, procedural surfaces and a tooltip. The sample intentionally does not distribute PlayOnline art or reproduce its full menu data. Test the full chain in Unity and VRChat, including outside dismissal, reopening siblings, disabling/re-enabling the view, scaled world canvases and focus behavior. No rendering-cost or parity claims are made without these tests.

## Delayed, viewport-aware contextual tooltips and sound cues

The existing decorative tooltip panel accepts two optional attributes:

```xml
<panel id="hint" tooltip-side="right" tooltip-gap="8"
       tooltip-delay="0.4" tooltip-viewport="true"
       style="width: 180; height: 60">
  <text id="copy">Contextual help</text>
</panel>
```

`tooltip-delay` is seconds of uninterrupted hover (0–5, default 0). A selected/focused button reveals its tooltip immediately; pressing, leaving an unselected control, disabling its CanvasGroup or deactivating its view cancels a pending or visible tooltip. `tooltip-viewport="true"` measures the trigger and tooltip in view-local coordinates, flips when the opposite side has more room, clamps fitting rectangles, and keeps the tooltip aligned if the view or trigger moves while visible. It does not escape clip/scroll ancestors; the compiler continues to reject those placements. Oversized tooltips retain their dimensions. The original fixed tooltip remains the default for compatibility. Enhanced options require LitMotion or VRCTween; Animator retains fixed immediate tooltips.

Both tween drivers consume the existing Selectable state signals and state-motion plan, with no additional pointer components or state dispatcher. Hover timing uses the existing scaled motion clock. Placement math runs only for visible enhanced tooltips, not for every state target. Measure its CPU cost with the existing benchmark; no Unity timing or rendering result is asserted.

Optional `click-sound="GuideClick.wav"` on a native button resolves a project AudioClip via the usual relative/Assets/Packages asset path. The importer shares one non-looping, non-autoplay 2D AudioSource per distinct clip in the view and adds AudioSource.Play to the existing Button.onClick event after other presentation listeners. It does not replace callbacks, alter pointer handling or intercept movement. Use the same cue on submenu triggers and close actions if desired. This is an activation cue, not an automatic hover cue. The supplied short, synthesized GuideClick.wav is original sample audio.

CascadeGuide.aui.txt now exercises both options. The local PML reconstruction script accepts `--cascade` to copy this template and its original sample audio alongside the reference chrome; select a tween backend before replacing the working .aui with the template. The source `help/in02.pml` uses separate hover actions to show contextual sheets; its final button uses a 200 ms appearance time. The enhanced tooltip is an authored extension of that pattern, not a claim that the original PML implements the same viewport algorithm or hover delay. The local assets must not be redistributed.

## Question and answer reference

The basis `qa01.pml` in the original archives contains a 524 × 28 category dropdown, a 520 × 150 scrolling question list, a 534 × 290 answer sheet with a separately scrolling body and a 150 ms opening animation. Its data comes from `basis/in03.pml` (two categories, 4 and 7 records). The question action updates a shared question/textbox index, displays the answer sheet, and restores focus to the exact question on closing.

The original-art `QuestionGuide.aui.txt` demonstrates the same interaction using existing native pages, ScrollRects, modal presentation and audio events. New `page-select="category"` on pages references a sibling select instead of tabs. Options must have page IDs as values in page order; the initial select index must match the default page. Both tween backends accept select change events, gate input during transitions and retain page content and scroll positions. LitMotion restores focus to the invoking question, including when another control in the same view had focus. VRCTween deliberately leaves movement unbound. Animator still uses tabs.

The local-only reconstruction uses the user's original archives:

```sh
python make_pml_reference.py --png original_png.zip --ang original_ang.zip \
  --qa-pml original_pml.zip --out /path/to/project/Assets/LocalQA
```

The specialized extractor checks the exact basis layout and record counts, imports the original category/question/answer text and Q/A art into the local template, and does not distribute those assets. Duplicate BasicGuide.aui, select LitMotion or VRCTween, then replace the duplicate's contents with QuestionGuide.aui.txt. A Japanese-capable TMP font/fallback is required for the local comparison. The reference uses real image elements for question markers and a square text glyph for the inline cancel icon; it does not translate all PML rich-text opcodes. The current native presentation lowers each record to one inactive authored modal, rather than binding a single shared answer textbox at runtime. This is a bounded 11-record interaction comparison, not an interpreter or arbitrary runtime data source. Unity import, rendering and actual pointer/controller behavior require qualification.
