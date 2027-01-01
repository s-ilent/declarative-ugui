# Changelog

All four Declarative uGUI packages use one synchronized SemVer release version. Patch releases contain fixes; minor releases contain substantive features. Historical preview identifiers in provenance and feature history are retained.

## Unreleased

- Reuse a fresh workspace scan during synchronous preparation analysis, deduplicate scheduled nested views and index child-first build traversal. Memoize per-compile source reads and sprite dimensions, avoid hashing binary images as text, and verify imported image dimensions on cached compile reuse.

- Select runtime typography on the resolved document before a single layout solve instead of recompiling custom-font views. Use typed TMP cache keys, reuse unwrapped measurements and avoid editor-wide probe scans during normal import.
- Distinguish source and imported-artifact dependencies in both typed integrations; retain missing input and nested preparation invalidation without blanket artifact registration for implicit font, icon and chrome dependencies.

- Reduce native hierarchy overhead: omit fresh hidden scrollbar chrome and transparent structural panel graphics, and remove the unnecessary progress fill wrapper in typed views. Retain scene-owned references on regeneration, preserve hit surfaces, and streamline generated part lookup and distribution-gap ordering.

- Omit baked-solver geometry from native runtime prefabs, retain the topology and creation recipes needed by native flow, and omit unused input metadata and zero static utility masks. Pack template occupancy to actual reserved slots, and retire pending interaction identity when parking a created element. Existing baked layout and prefab formats remain readable.

- Store bound style overrides in a lazily allocated sparse pool, pack state-rule lists to their tag-bucket upper bounds, and defer unused utility masks and animation handles. Preserve serialized tables, dynamic classes, binding shorthand expansion and direct-write reconciliation; add runtime storage and growth regressions.

- Standardize the Package Manager author for all four coordinated packages to Silent, retaining original upstream attribution and license notices.

- Compare old and new final state targets on class and logical input changes instead of repainting every touched channel. Restore the normal value when the last state rule is removed, preserve direct-write reconciliation and avoid restarting unrelated transitions. Retarget only the offset channel on baked layout moves.

- Track actual variable substitution dependencies (including nested fallback and runtime alias references), skip non-templated declarations and unrelated properties during theme flushes, and apply only changed winning state values while retaining normal inheritance. Preserve exact small style changes and rapid theme update behavior. Add runtime alias/fallback and masked-state regression tests.

- Add repeat refresh solve-count, popup-anchor, row-input identity, selection/label and capacity regressions and a multi-sample Unity data-refresh profiling workload. Suppress stale cancellation notifications from recycled VRChat input slots, matching the managed adapter.

- Preserve stable repeat refreshes without unconditional baked-layout invalidation. Share row identity retirement across the managed and VRChat adapters, including pending text input, anchored popups, and pointer state; expose `InvalidateRepeatRows` for controller-owned filter/sort replacements and adopt it in Signal. Avoid unchanged scroll-position writes.
- Make dynamic dropdown label population linear in option count rather than rescanning selection marks for every label; guard unchanged option activation, input display and popup height writes.

- Coalesce baked runtime layout wakes across explicit solves and nested-view wakeups; respect disabled automatic relayout even when a delayed event was already queued. Skip unchanged size/edge inputs and redundant RectTransform anchor/pivot/popup writes. Add managed Play Mode solve-count and geometry coverage.

- Avoid subtree cascade work for unchanged bound style overrides, preserve exact small component changes and re-establish bindings after direct property writes. Stop single-result tag/class lookup at the first match instead of allocating multi-result arrays. Apply to managed and VRChat runtime sources and add managed runtime regression coverage.

- Make managed delayed-event dispatch a single ordered pass with stable compaction instead of restarting the scan and shifting the list after each callback. Preserve reentrant cancellation and next-frame enqueue semantics. Add scheduler Profiler markers, burst/cancellation tests, a 1/10/50/200-owner profiling workload and a stable-text-write phase in the Signal trace.

- Reuse parsed inline declarations across cascade, semantic analysis and runtime rule lowering; skip literal-only analyzer parsing and avoid allocating empty procedural control-part styles. Preserve source diagnostics, binding order, and state-only recipes.

- Reduce code generation and fingerprint allocations by streaming the unchanged UTF-8 prefab hash input, reusing style-key sorting lists, and constructing the signed controller without intermediate full-source copies. Test exact legacy hash and generated-source parity for both runtime targets and Unicode chunk boundaries.

- Optimize the traced style cascade: index selectors by class/tag, reuse ordered matches per element signature, iterate only inherited properties, evaluate procedural state chrome once per normal style, and reuse successfully validated declaration values during cascade and rule lowering. Preserve independent element styles, state/backdrop precedence, provenance and diagnostic positions.

- Add opt-in compiler phase traces with warm-run timing/allocation summaries and Chrome trace JSON, a source-validation benchmark, Unity importer profiler markers and an explicit Signal Play Mode interaction workload. Keep instrumentation separate from generated source and artifact hashes.

- Refine both Signal listening desk demos for narrower viewports: use supported responsive stack alignment, independent scrollable pages and an adaptive shared transport without duplicating controls. Move workspace clipping to a supported panel. Validate the importer stack/grid contracts in portable sample tests and add a managed Play Mode resize/identity regression.

- Avoid duplicate text metric calls in the shared layout solver, preserving exact per-node/style/text/width inputs and per-language results. Defer native baked authoring geometry until the final TMP measurer is available, avoiding an approximate solve and a second parse/cascade/analyze pass. Add portable call-count and deferred/eager layout parity tests.

- Native editor performance: collect dependency classifications from one expanded document, deduplicate repeated background lookups and cache typography path/asset resolution within the import. Retain missing-source tracking and public dependency enumeration; add a Unity regression fixture.

- Extend the standalone compiler with an explicit typed runtime workspace mode. Validate every shipped managed and VRChat gallery view using package themes, languages, icon names and nested-view declarations; retain deterministic generated-source checks.

- First CI follow-up: admit procedural modal chrome in the typed native runtime (the existing builder already emits the SDF surface); correct advanced template view names and the component focus fixture. Refresh the reviewed golden controller against the actual CI artifact, with only the previously implemented default-page, bounded selection and input retranslation differences.

- Developer validation: run the shared compiler's portable NUnit fixtures and shipped native presentation sources on Linux and Windows, compile both typed Signal demos, check synchronized release metadata and canonical managed projection on pushes and pull requests, and provide a local licensed Unity batch runner. Preserve test receipts and fail on golden differences. No runtime/package version change.

## 0.4.1

- Fix native authoring validation for `background-feather` and stop anonymous dropdown options from entering the generated hierarchy ID dictionary.
- Build modal Animator controller layers before assigning the controller.
- Discover explicit prefab and click-sound dependencies before import, retain missing-source dependencies, and stop declaring unused fallback chrome/TMP artifacts for native-only views. Include exception stack details in unexpected importer diagnostics.
- Extend the sample import regressions to check the first bulk refresh, anonymous option labels, click audio and the modal controller graph. Unity verification pending.

## 0.4.0

Coordinated native layout, presentation, procedural styling and typed-runtime update. All four UPM packages use version 0.4.0. This source release consolidates the implementation and regression fixtures; Unity import, UdonSharp compilation, client interaction and performance qualification of this exact revision remain outstanding. See [the current validation checklist](com.declarative.ugui/Documentation~/VALIDATION.md#040-qualification-checklist).

**Highlights:** reusable inline presentation components, typed navigation and contextual overlays, animated disclosure and timed notices, expressive lifecycle motion, responsive runtime flow and the original Signal listening desk application. The SDK-free base importer continues to use Animator by default; LitMotion and VRCTween remain optional.

- Add explicit controller-driven reversal for native crossfade page pairs in LitMotion and VRCTween. Retarget both page roots and scoped descendant schedules from their live poses, restore asymmetric channels and preserve navigation input gates and history. Add Play Mode regression coverage; Unity execution pending.

- Publish bound slider edits even without handlers; route shared slider and select edits through the typed silent setters, synchronize shared slider defaults, and keep application handlers single-shot. Add synchronized player/footer gain controls to Signal and an imported managed Play Mode qualification fixture spanning transport, history, row context, cascade, notice expiry, disclosure and reduced motion. Unity execution pending.

- Reserve dynamic select rows after inline template expansion, including per-instance capacities, and accept exactly eight nested component levels. Add independent typed modal and select component regression fixtures and use shared bound transport and contextual menu components in both Signal listening desk samples. Unity execution pending.

- Retarget scoped descendant lifecycle tracks during fixed dialog reversals in both native tween adapters. Preserve live alpha/scale, handle asymmetric enter/exit channels and retain the parent input shield. Add a composed reversal Play Mode fixture.

- Support programmatic mid-transition reversal of simple fixed native dialogs in both tween adapters, preserving live alpha and pose across different enter/exit channels. Keep branch and context-dependent transitions gated; add a play-mode regression fixture.

- Add named visual scale origins for native page and modal effects across Animator, LitMotion and VRCTween. Combine origin compensation with slide offsets without changing layout pivots. Add geometry and compiler regression fixtures.

- Add import-time reduced presentation motion for native-only views across Animator and tween adapters, preserving navigation, exit actions and notification dwell. Correct the native style allowlist for scale and slide tuning and add regression fixtures.

- Add configurable native lifecycle scale factors and horizontal/vertical page and modal slide offsets across Animator, LitMotion and VRCTween, preserving defaults for existing assets. Validate effect channel ownership and add compiler fixtures.

- Harden runtime transition completion: ignore settled surfaces, preserve pending exit on repeated Hide, keep popup placement from overriding active motion, and settle visibility on hide or inactive ancestry. Include Signal in both imported-sample audits and add completion regressions.

- Add Signal listening desk, an integrated local multimedia application sample for both typed runtimes: responsive three-page workspace, history, reusable covers, contextual menus, favorites, timed feedback, track information, transport/seek/gain/mute and reduced motion. Include three original short PCM audio sketches and explicit local AudioSource setup.

- Integrate typed animated disclosure and fading/timed notifications into the shared runtime visibility binding path. Use native LayoutElement measurement and one delayed visibility schedule per view, refresh notice dwell, publish timeout via typed properties and respect reduced motion. Add regression fixtures (Unity execution pending).

- Expand native lifecycle, page and modal easing across Animator, LitMotion and VRCTween to the same thirteen monotone presets. Preserve existing ease IDs and add compiler/curve fixtures.

- Add a typed view motion profile for distances, direction, scaling origin, easing, durations and reduced motion. Preserve active poses during reversal and guard sequential page entry and view completion against stale delayed events. Regenerate managed projections and add motion fixtures (Unity execution pending).

- Extend typed anchored popups to repeat-row controls and cascading modal branches. Reject ambiguous/cyclic ownership; close descendants when a parent closes and invalidate stale anchors on repeat remaps/page exits. Extend the catalogue example and add branch/codegen regression fixtures (Unity execution pending).

- Add fixed-size trigger-relative popups to both typed native runtimes. Shared modal actions follow the initiating fixed control, flip and clamp to the viewport, reuse click-away dismissal and synchronize bound visibility. Add popup codegen and geometry tests; Unity qualification pending.

- Add procedural `background-feather` solid rounded backdrops with asymmetric exterior feather distances, expanded non-raycasting Image geometry, independent inset border alpha, shared recipes and a bright waterfront sample. Compiler, geometry and graphics regression fixtures added; Unity execution pending.

- Add bounded page visit history, back/forward controls and generated controller APIs, page-select navigation and selected-state page-nav panels to both typed native runtimes. Preserve existing transition engine and silent property changes; add regression fixtures and authoring instructions (Unity execution pending).

- Integrate bound instant disclosure, exclusive accordion groups and manual notices into typed native runtime controllers. Reuse existing boolean bindings, native visibility and signal dispatch. Timed and animated runtime variants were added in the subsequent visibility-motion pass above. Add shared-target regression fixtures and documentation (execution pending).

- Support runtime page links and modal open/close actions in both typed controller targets, including contextual repeat-row handlers. Publish page/modal state through existing bindings and synchronize bound controller page selection, initial state and shared toggle consumers. Add codegen regressions; Unity execution pending.

- Scope inline component presentation references together with instance IDs: navigation, modal actions/context text, focus, disclosure and notices. Preserve ordinary values and typed bindings; support explicit outer-ID forwarding to nested components. Add compiler regressions (execution pending).

- Add native runtime `stack-below` responsive rows with intrinsic and unequal-sized children, stable control identity and shared width-change scheduling. Add responsive mixer samples and regression fixtures; Unity execution pending.

- Add opt-in width-fitted native runtime grids (`grid-fit="true"`) with adaptive columns, equal width distribution, and native preferred height. Preserve control identity and ordinary fixed-cell wrapping.
- Extend responsive library demos and compiler, layout and imported-asset regression coverage. Unity/UdonSharp qualification pending.

## 0.3.1

- Fix contextual runtime tooltip and dropdown Canvas sorting when generated inactive or under an inactive ancestor. Serialize override sorting and layer order through shared overlay construction; tooltip order 90 remains below the interactive popup order 100.
- Add inactive-overlay, imported select tooltip audit and dismissal regressions. Unity/ClientSim execution is pending.

## 0.3.0

- Extend existing runtime contextual tooltips to sliders, selects, toggles, tabs and inputs, using the same pointer signals, delay, viewport fitting and dismissal. Select tooltip children are distinct from authored and reserved options.
- Add compiler/layout regressions and procedural gallery examples. Unity and ClientSim validation remains pending.

## 0.2.1

- Fix UdonSharp compilation of native select scrim lookup by using explicit guarded component retrieval rather than a conditional cast expression. Preserve the same resize behavior in the generated managed runtime.
- Add shared native select scrim resize and missing-child regression cases (Unity execution pending).

## 0.2.0

- Retire the `0.1.0-preview.N` package version scheme and synchronize all four package manifests and internal dependency pins.
- Integrate the native responsive layout, procedural control chrome and symbol rendering, nested presentation navigation, and runtime/editor improvements accumulated on main after preview.23.
- Unity and VRChat SDK qualification of the integrated release remains pending.

## 0.1.0-preview.23 and earlier

Historical development snapshots. See the repository commit history and package source attribution maps for provenance.
