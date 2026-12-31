# Validation status

## Automated source validation

The repository now has separate GitHub Actions jobs for the portable compiler/sample suite (Linux and Windows) and the Node-based release/projection checks. See [developer instructions](Developer/README.md) for the local commands and licensed Unity batch runner. The source workflow is a regression gate, not a claim of successful Unity import or runtime execution. Inspect the actual run result and retained TRX output for the specific commit.


## 0.4.0 qualification checklist

The 0.4.1 importer patch additionally requires a clean first refresh of both sample folders, with anonymous select options, feathered backdrops, nested StatusChip prefab, GuideClick audio and completed Animator modal controllers. Verify that unused fallback chrome/TMP artifact diagnostics no longer flood the Console. Do not force a second import before checking the first result.

The four manifests and internal dependency pins are synchronized at 0.4.0. This version consolidates the presentation, runtime, procedural and responsive layout changes in the changelog. Test source and repository consistency are not evidence of successful compilation or runtime execution. Record the exact package commit, Unity version, SDK/library versions, test logs and visual results for each configuration below.

| Configuration | Required checks | Status at release preparation |
|---|---|---|
| Base package alone, Unity 2022.3 | Fresh SDK-free install; Edit Mode compiler, component, sample, native layout, regeneration and SDF tests; World Canvas and Component imports; default Animator presentation | Pending |
| Base + LitMotion 2.0.2 + presentation adapter | Import feature guides; Edit/Play Mode lifecycle and state motion tests; fixed dialog and crossfade reversal, asymmetric channel recovery, nested page gates, focus, reduced motion, disclosure and notice expiry | Pending |
| Base + managed runtime + LitMotion 2.0.2 | Prepare current Managed runtime demo; Edit and Play Mode tests, including ManagedCodegenTests, ManagedImportedViewTests and ManagedRuntimeTests; no SDK references or generated prefab sidecars | Pending |
| Base + VRChat runtime, compatible Worlds SDK/UdonSharp | Prepare runtime and presentation Udon programs; run VrcPresentationTests, AuiGalleryImportTests and shared runtime tests; validate backing heaps and persistent listeners; test actual client interaction | Pending |
| Visual / performance | Render responsive widths and world-space stereo, procedural feathering over bright content, TMP labels, anchored popups, overlays, clipping and masking; profile real Canvas rebuilds, allocations and frame time | Pending |

### Integrated application acceptance

Use the Signal listening desk in each typed runtime (install only one copy of the corresponding Demo sample, and prepare its generated controller). Run the [managed instructions](../../com.declarative.ugui.managed/Samples~/Demo/README.md) or [VRChat instructions](../../com.declarative.ugui.vrchat/Samples~/Demo/README.md). Verify:

- Discover, Library and Now playing, history, selected navigation and layout at wide and narrow widths.
- Shared player/footer transport and volume, seeking, pause/resume, mute, previous/next and both silent-preview and assigned-audio modes.
- Row-local context after filtering, cascading popup placement and branch dismissal on page exit or data remapping.
- Independent reusable component instances, scoped references and dynamic select capacity.
- Disclosure interruption, live reduced-motion changes, notice refresh and timeout even with motion disabled.
- No duplicate controls, unexpected allocations at idle, generated prefab sidecars, or scene references stored on importer assets.

Native-only tween page reversal is an explicit driver action for crossfades; sequential navigation, contextual/fit-dependent dialog reversals and Animator live-pose reversal remain outside that contract. Exercise the supported variants rather than treating all motion backends as identical.

These are acceptance criteria, not completed results. Historical validation records below remain attached to their original revisions and are not promoted to 0.4.0 qualification.

## Historical validation

## Unity 2022.3 qualification

1. Import TMP Essentials; install the base package alone in an ordinary project. Import Native UI examples; drag the four `.aui` assets into the scene, not sidecar prefabs. Check AudioBrowser (720×450), NativeHud (480×270), BakedCard (300×120), MonitorPanel (500×300). StatusChip.prefab is an authored input only.
2. Scroll the browser to the last track and drag its scrollbar. Resize its Canvas to confirm the viewport expands when the scrollbar hides. In MonitorPanel change the slider and toggle; check that the texture and overlay resize together and controls respond to UnityEvents. Check layers/borders and text rendering.
3. Run SampleTests, RegenerationTests, NativeCompilerTests and original upstream tests. Exercise insertion/reimport, stable fileIDs and instance overrides/UnityEvents, dependency changes, diagnostics, typography and actual rendering. Imported IDs are controlled by Unity; preservation is not guaranteed on output mode change or invalid markup.
4. In a VRChat SDK project install the optional package too. Follow RUNTIME-QUALIFICATION.md and the optional Demo README; run original gallery self-test and native runtime demo, including repeat insertion and scroll. Run AUI → Validate Selected Runtime Prefabs. Native runtime remains restricted; use original solver for advanced layout. SDK-free static authoring needs no VRChat SDK.
5. Confirm no generated prefab sidecars and no scene-reference importer settings. Test direct scene authoring separately via the scene window.

## Qualification in Unity 2022.3

1. Import TMP Essentials and package samples in a fresh project. The three `.aui` sources should appear as prefab assets without any `.dui.prefab` or `.world.prefab` outputs. Drag each into the scene and inspect layout (720×450, 480×270, 300×120). The authored StatusChip.prefab is an input and stays.
2. Choose Component mode on a separate new source; apply and place beneath a Canvas. In the Hierarchy select the Canvas, open Tools → Declarative uGUI → Scene authoring, drag the .aui asset into the source field, and try both scene operations. Check placement sizes and native controls. The importer Inspector must have no scene object field.
   Inspect the unmodified Audio Browser import: no AUI117/AUI206 or unused-class Udon font advisories. Introduce an unknown class and check that a real warning is grouped, expandable, and has a source location; introduce invalid markup and confirm an actual error is reported.
3. Run RegenerationTests, SampleTests, NativeCompilerTests and upstream tests. Check stable local IDs, instance overrides/UnityEvents, insertion/deletion, source stylesheet dependency reimport, actual glyph and background pixel tests, and geometry.
4. Create actual project TMP font assets; use inherited font-family, direct path and named @font-face. Check fonts, explicit weights, material, italics and spacing in native and baked views. Confirm edited font/material assets trigger reimport. Baked layout should measure using the same TMP settings used for rendering.
5. Confirm the component source can be nested in authored prefabs/variants. Referenced controls within an imported source are materialized with dependency tracking; live nested instance links are not promised. Check scene overrides after reimport and after malformed edits. Unity owns imported local IDs; last-good output on failed import is not guaranteed. Change output mode only on unreferenced assets unless reviewed.
6. Test VRChat interaction separately; no VRC SDK required for generic package. The optional original AUI runtime requires separate SDK qualification.

No migration utilities or legacy cleanup were added. Existing old sidecars are user-owned files; package code no longer creates or updates them.

## Preview.10 — presentation pass

Starting point: supplied preview.9 two-package archive. Added native anchored out-of-flow composition, clipping, opacity, composite controls and a narrow native Selectable state backend reusing AUI's resolved states and transitions. Added BasicGuide with original sample artwork and Unity tests covering state events and resizing. Ran sample art generation and metadata/source checks. No Unity or C# compiler in the container: no new C# compile, actual Unity import, layout/interaction tests or render/performance comparison executed. The runtime implementation remains unchanged, with only a diagnostic rejecting the new native-only clip attribute in its editor host. No migration or generated sidecars.

## Preview.11 — native Animator and sprite sequence pass

Started from preview.10 and retained both packages. Executed original category art generation, inspected the 11-pair contact sheet and checked package XML/JSON, metadata and provenance.

Unity and C# toolchain are still unavailable. No Unity import, Animator playback, event-trigger evaluation, clip sampling, local fileID stability, VRChat test or performance measurement has been executed. New Unity tests cover graph subasset persistence, actual multi-target clip sampling, looping frames, a free-running image, pointer-state transitions including rapid reversal and reimport ID stability. In Unity test the MotionGuide in Play Mode, then measure the cost of the 11 Animators before using this approach widely. The new native motion profile is opt-in and direct editable scene generation is rejected for it. The preview.10 simple skin path is retained. No migration or generated sidecar files.

## Preview.12 — lifecycle motion and alternative engines

Started from the exact preview.11 archive. Added resolved entry/exit/stagger schedules, Animator clip lowering and independent VRCTween/LitMotion runtime adapters. Reviewed the public VRCTween SDK and pinned LitMotion 2.0.2 API/assembly/package documentation. Added a sample using existing original artwork, a common schedule, native sprite swaps and a working-source close event, plus compiler, import/clip, LitMotion runtime and VRChat import test sources. The original upstream Udon runtime files are unchanged; new driver/program are additional files. New third optional package must be installed only in non-VRC projects. No per-view prefab/animation/program source sidecars. See PRESENTATION-BACKENDS.md for a reproducible comparison.

Unity and C# compilation are unavailable here; .NET installer access failed due to DNS. Neither optional adapter has been compiled, program asset prepared, or playback validated in Unity/VRChat. No rendering or speed measurement. The lifecycle Animator is only a new schedule backend; multi-target state animations and sprite sequences still use the old path. Review the test logs before considering this qualified.

## Preview.13 — tween state and sequence motion

Started from the exact preview.12 source package. Implemented a shared resolved state plan, native Selectable SpriteSwap signal lowering, LitMotion and VRCTween state drivers and optional program preparation. Retained existing Animator and cheap native control paths, upstream runtime and previous metadata GUIDs. Added InteractiveGuide using the existing art, plus adapter import and LitMotion PlayMode regression sources. No migration, no generated prefab/controller/clip sidecars. Both runtime engines scan native state signals once per frame; no custom per-frame interpolation. The VRC state driver depends on SDK-exposed Image.overrideSprite and Selectable.IsInteractable; these have not been verified through UdonSharp compilation here. No C# compile, Unity import, SDK program compilation, playback, rendering or performance tests executed. The new state motion implementation is source-complete but remains unqualified in Unity/VRChat. See PRESENTATION-BACKENDS.md.

No migration utilities included. No preview.11 C# build, Unity import, actual render, runtime event execution or stable-fileID test has been run here.

## Preview.15 multimedia text

The presentation changes build on the integrated preview.14 tree. Core animation bakers, tween adapters, native controls, scene authoring and original runtime implementations are unchanged. New compiler cases cover accepted rich labels and invalid sprite/vertical alignment combinations. New Unity tests compare formatted baked heights against TMP preferred metrics and check an explicit local TMP Sprite Asset produces an inline sprite character in native and baked mode. Import RichGuide with TMP Essentials and a configured default sprite atlas, resize it, and check mixed-size text, explicit line breaks, icon wrapping and top alignment. Test with a Japanese TMP font/fallback and the project's line-breaking settings separately. No C# compiler or Unity Editor was available for these changes; tests are added, not executed. No performance or visual qualification is claimed.

## Preview.16 native page groups

Compiler cases cover crossfade/sequential membership, source default, reordered tabs, and invalid viewport/group configuration. Editor regression cases instantiate an imported view, inspect the state machine and persistent tab listener, sample both transition clips at their midpoint/end, and check page visibility, opacity, interaction gates, selected tab and viewport geometry. Import PageGuide, enter Play Mode, click each tab (including rapidly), resize the Canvas, toggle music off, leave and return to settings, and verify the setting survives. Check the same behaviour in a VRChat world build with native Animator events. Check both tween importer choices with other presentation effects; the page group remains on Animator. No Unity Editor or C# compiler was available for this pass, so these tests and real navigation have not been executed. Popup menus, tooltip timing and dedicated tween page adapters remain future work.

## Preview.17 tween page navigation

The core importer dispatches its existing page plan to the selected presentation backend. Import regressions for both optional adapters check reversed tab ordering, source default, page references, event wiring, zero Animator/clip outputs and no prefab sidecars. The VRChat test also checks the backing Udon heap receives pages and tabs. LitMotion Play Mode regressions exercise crossfade/sequential playback, invalid/current-page requests, rapid requests, interaction gating, cancellation on disable, and retained toggle state. Prepare the VRCTween program and exercise PageGuide in ClientSim and an actual client; check both modes, repeated switching, disabling/re-enabling the host, and native tab hover/disabled styles. The dedicated tween backends are implemented but Unity compilation, Udon preparation, client playback and performance tests remain outstanding here. Popup menus and tooltips remain future presentation work.

## Preview.18 import repair

Replace CLR null-coalescing on Unity component lookups with Unity-aware null checks in state motion, lifecycle and page baking. The missing-component sentinel in editor imports must be replaced with an actual CanvasGroup before setting its properties or binding it. Also use Unity-aware lookup of composite control labels in the tween baker. Nested prefab validation distinguishes missing assets, non-RectTransform roots, unsupported source types and cycles; known prefab and component AUI sources do not depend on PrefabUtility classification during importer execution. Register source dependencies even before an imported object exists, and artifact dependencies for existing non-stylesheet sources. Added regressions for real prefab and imported component references and the combined InteractiveGuide sample. Existing MotionGuide, ArrivalGuide and page tests cover the other reported import paths. Unity compilation and import tests remain unexecuted in this environment. Reimport the existing .aui files after updating packages; inspect the resolved prefab path in the new diagnostic if the nested reference is still missing.

## Preview.19 native overlay presentation

Compiler tests cover the existing modal model, dialog and popup geometry, unknown action IDs and invalid placement. Core import regressions sample actual Animator open/close clips and check the full-view shield, draw order, anchor geometry, persistent button targets, inactive state and interaction gating. Both tween adapters have import regressions for native popup wiring without Animator assets; the VRChat case checks backing Udon variables. A LitMotion runtime case checks gating, conflicting requests, cancellation and restoration of original interaction flags. ModalGuide and PopupGuide reuse the presentation artwork. Import them and exercise open, backdrop dismissal, explicit close, repeated toggling and host disable/re-enable with all three backends. Check visual alignment after resizing, especially the authored popup offsets. Unity, C# compilation and Udon preparation are not available here; tests are added but not executed. Native keyboard focus restoration, nested overlays and automatic anchor-to-trigger popup placement remain outstanding.

## Contextual tooltip presentation

Compiler regression cases check the four placement sides, state lowering and invalid owner, clipping and gap configurations. Native import cases inspect the actual anchors, pivot, offset, ignored layout, non-raycasting CanvasGroup and five state clips. Optional adapter import cases check the existing alpha target arrays and absence of generated Animators/clips. Import TooltipGuide with all three backends, hover and click each control, move selection, disable buttons and resize the canvas. Prepare the VRCTween program before testing that backend. Unity and Udon execution have not been performed here. The managed runtime projection is unchanged.
