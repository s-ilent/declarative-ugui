# PML presentation benchmark — first implementation

## Evidence and scope

Inspected the supplied Shift-JIS PlayOnline PML archive (`polv_jp_pc_pml_deo.zip`), particularly `help/basis/pm01.pml`, `help/in01.pml` and `help/in02.pml`, and the corresponding static and ANG-frame PNG archives. `pm01.pml` specifies a 640×380 sheet at (0,60), a 380×380 decorative image at (260,-15) within it, a section strip at (350,65), and title sheet at (30,53). `in01.pml` builds repeated menu images at 30-unit intervals and uses independent sheets with appearance parameters. `in02.pml` changes another named image's sequence on mouse enter/leave. The latter is not a simple two-frame sprite swap; this release does not claim to reproduce its animation semantics.

The new sample recreates this general spatial composition, not the complete manual or the exact PML program. It uses English sample content, an approximate menu and detail panel, actual flow inside those panels, and an original sample skin. The source sizes of the visual assets are retained (640×480 backdrop, 40×380 sheet, 190×190 watermark enlarged to 380×380, 594×78 title strip, 257×26 section strip, 254×24 menu). No original PlayOnline assets are bundled. PML transitions, navigation commands, modal behavior and sequence/timer interpretation are out of scope for this first pass.

## Local original-art comparison

Use the included standard-library Python tool from the embedded package directory, with the supplied archives:

```sh
python Tools~/pml-reference/make_pml_reference.py \
  --png /path/to/polv_jp_pc_png_deo.zip \
  --ang /path/to/polv_jp_pc_ang_deo_unp_png.zip \
  --out /path/to/UnityProject/Assets/PMLComparison
```

This copies the benchmark source and stylesheet with fresh Unity GUIDs and extracts precisely eight texture outputs from seven distinct original PNG entries. The tool checks exact suffix matches and dimensions, refuses to overwrite a populated directory, and does not extract arbitrary paths or write prefabs. MenuNormal/hover use the first two extracted `mn01s.ang` frames, and press reuses the second frame because the exact original sequence logic is not yet recovered. The original frame data stays local. Import TMP Essentials, open Unity, drag `BasicGuide.aui` into the scene, and inspect the result. Do not redistribute the extracted game artwork with the toolkit. The bundled original-art sample is independently runnable without these archives; `make_demo_art.py` regenerates that art using Pillow.

## What this release should demonstrate in Unity

- The background and watermark remain in place as the responsive detail region grows.
- Source-order overlays do not consume flow space. The watermark clips at the content sheet boundary.
- All six composite menu buttons have a single hit region, non-raycasting decorative children and a skin image. Hover/press changes the sprite; return restores the normal sprite. Back/Next use linear tint transitions.
- The detail and menu panels retain native LayoutGroups; `RectMask2D`, `CanvasGroup` and `Selectable` are built-in components. No Udon is needed for these visual behaviors. Actual button actions must be wired in the scene.
- Resizing the Canvas from 640 to 760 units widens the sheet and detail panel without moving the left menu or baking another prefab. Imported `.aui` remains the only generated hierarchy asset.

## Next work (not implemented here)

1. Multi-target skin/state rules and animation clips or a runtime adapter: descendant opacity, transforms, multiple visual layers, sprite sequence playback, entrances/exits, delays and stagger. Reuse original AUI rule tables and Udon transition implementations where appropriate; don't invent a new interpreter. Native Selectable remains useful for one-target feedback without runtime dependencies.
2. Rich inline sprites/text, precise text metrics, nine-slice skin conventions, authored focus/raycast semantics, scrollbars and page/menu systems.
3. Recreate the `help/in02.pml` animated category screen and a real nested help page. Compare Unity screenshots, input traces, hierarchy size and draw calls against reference layouts before declaring parity.

## Actual validation boundary

The local extraction tool was executed against the supplied PNG and ANG archives; all requested texture dimensions matched and original asset bytes were preserved. The original-art generator was executed. Unity and a C# compiler are not available in the packaging environment. The C# compiler tests and Unity import, geometry, pointer-event and resize regressions are included but were not run. No Unity screenshot or performance result is claimed. The supplied preview.9 is the exact starting archive; original AUI runtime source is retained.

## Preview.11: category motion benchmark

The second source inspected is the supplied Shift-JIS `help/in02.pml`: eleven category sheets in three columns, most using a 198×49 `siNNs.ang` background, separately drawn text and a transparent link image. Pointer enter requests sequence 3 on that named image; pointer exit requests sequence 0. The GM-call tile is disabled in the source. The extracted archive contains two 198×49 PNG frames per `si01` through `si11`. This does not establish the ANG sequence playback table, its timing, or the exact meaning of sequence 3.

`MotionGuide.aui` recreates the category layout with reusable inline components, one transparent Button per category, an independent hover sequence image, opacity highlight, and text color feedback. Native state styles are compiled into Animator clips within the imported AUI asset. Visual scale animation is applied to art rather than the hitbox. Eleven distinct original sample tile skins, each with two frames, are generated by `make_motion_art.py`. The English content, tile spacing, 5 fps loop and 120 ms blend are intentional approximations; no original game art is distributed. The sample is not an implementation of the PML links or help-page actions.

For local comparison run the earlier extraction command with `--motion` and a new empty output directory. This also extracts all 22 category frames from the user archive, preserves exact bytes and imports the MotionGuide markup/stylesheet. The disabled tile uses the extracted `si10` art as a static preview instead of reproducing the source's separate PNG. The legacy (no flag) extraction still writes only BasicGuide and its assets.

This pass completes the first native multi-target state/sequence lowering, not PML animation parity. Enter/exit, stagger, coordinated page transitions, focus/tooltips, navigation and exact ANG decoding remain outstanding. Animator assets and clips are generated inside `.aui`; no runtime code generation or sidecars. The optional original Udon runtime remains unchanged except its editor host diagnoses native-only attributes.

## Preview.12: staged presentation benchmark

Reopened the supplied `help/in02.pml`. All eleven category sheets specify an array-driven delay (`600 * $ic_sts[index]`) and a wait field; a separate sheet specifies an appearance time. This supports a staggered presentation benchmark, but the extracted assets and source alone do not establish the exact runtime semantics/timing of wait and transition types. `ArrivalGuide` uses the existing original artwork with authored 180–220ms entrance, 120–160ms exit, a 45ms direct-child stagger and modest scaling. It uses native sprite swapping rather than multi-layer state animations to isolate lifecycle cost. This is a deliberately authored reference-inspired schedule, not an exact PML timing reconstruction. No original art is bundled. All three lifecycle backends consume the same cascade and schedule. Compare in actual Unity and VRChat before claiming parity.

## Preview.13 — combined interactive presentation

`InteractiveGuide.aui` combines the MotionGuide's eleven original-art category controls with ancestor-sheet/title/column entrance and exit motion. Existing artwork and layout dimensions are unchanged. Import with Animator, VRCTween or LitMotion to exercise the same declarative state and lifecycle schedule. The latter two generate one state driver and one lifecycle driver, not per-control Animators. The state driver observes native Selectable state tokens once per frame and only dispatches changed tweens; sprite frames are discrete and elapsed-time indexed. See PRESENTATION-BACKENDS.md for the qualification and profiling procedure. No original PML artwork is bundled and no Unity rendering or performance claims are made for this preview.

## Multimedia text benchmark (preview.15)

`RichGuide.aui` reuses the original sample sheet and title art and adds mixed-size emphasis, colour spans, explicit line breaks and an inline icon. Unlike a row of separate Image/Text components, the icon is part of the same TMP text flow. The project supplies its TMP default sprite asset or a local atlas of its choice. Baked layout now passes the formatted string to TMP rather than stripping tags for measurement. This is an authoring improvement, not a reproduction of PML's exact font rendering or line-breaking semantics. Unity import and visual comparison remain to be executed.

## Coordinated chapter benchmark (preview.16)

`PageGuide.aui` keeps the PML-inspired backdrop, watermark and title in place while switching three independently laid-out native pages. The tab strip is live, including the selected skin; a native toggle on the second page exercises persistence across chapter navigation. It uses the upstream AUI page-group model, not a new markup language. Crossfade and sequential presentation are compiled to a bounded native Animator controller. Page controls and navigation are gated during transitions, and inactive pages are deactivated. This is a chapter-navigation benchmark, not a full reproduction of PML commands or modal behaviour. The preview.16 page controller was Animator-only; preview.17 adds the matching tween drivers. Actual editor and client validation remain outstanding.

## Tween chapter navigation (preview.17)

PageGuide now uses the selected presentation backend for chapter fades as well as any other lifecycle/state effects. VRCTween and LitMotion replace the pairwise Animator clips with one event-driven driver per page group, two fades and one completion handle while moving. No driver polls at idle. Both adapters retain the page objects, gate input and settle on the destination if disabled mid-transition. Compare actual idle and transition cost in the target Unity/VRChat environment before choosing a backend.

## Overlay benchmarks

ModalGuide and PopupGuide reuse the existing presentation artwork and AUI modal model, with dimmed dialog and transparent outside-click shield variants respectively. Both retain underlying controls and use the selected presentation backend. The popup placement is explicitly authored relative to the view; this is not a complete PML cascading-menu engine. Verify rendering and interaction in Unity before claiming presentation parity.

## Contextual guidance benchmark

TooltipGuide adds button-relative contextual panels, using the existing state-motion pipeline instead of an independent animation system. The panels follow their owner RectTransform, stay out of flow and do not intercept input. This is a fixed-side tooltip benchmark; delayed hover, global overlay positioning and cascading menus remain outstanding. Unity visual qualification is required.
