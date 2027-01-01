# Developer reference

This section is for contributors, maintainers, and automation working on the package itself. If you want to build an interface in Unity, start with the [user guide](../User/README.md).

## Architecture

The shared AUI compiler (`Core/AuiCompiler.cs`) parses markup and styles, resolves the cascade, and produces the same document model used by both the native importer and optional runtime. The native authoring profile (`Core/Resolve/NativeAuthoring.cs`) checks which features the selected native/baked layout can express. `Editor/ViewImporter.cs` creates the imported GameObject; `HierarchyWriter.cs`, `HorizonLayout.cs` and `Typography.cs` configure actual Unity objects. `WorldPrefabAuthoring.cs` supplies World Canvas output.

Dynamic AUI behavior is canonical in the VRChat runtime. The managed package projects shared source for ordinary Unity, keeping platform adapters separate. Regenerate that projection with `node com.declarative.ugui.managed/Tools~/sync-runtime.mjs` and run its `--check` mode when changing canonical runtime or shared editor sources. See [AGENTS.md](../../../AGENTS.md) for coordination, release and attribution requirements.

## Technical references

- [Native implementation history](Native-implementation-history.md): the former long package README, retained as engineering history, not current setup instructions.
- [Horizon audit](../HORIZON-AUDIT.md) and [upstream parity](../UPSTREAM-PARITY.md): existing upstream functionality and integration status.
- [Procedural panel styles](../PROCEDURAL-STYLE.md): detailed syntax, shader internals, control part styling, batching and qualification.
- [Presentation backends](../PRESENTATION-BACKENDS.md): animation architecture, navigation, overlays and comparative profiling.
- [Validation](../VALIDATION.md) and [runtime qualification](../RUNTIME-QUALIFICATION.md): tests, historical results and required Unity checks.
- [Original AUI README](../Upstream/README.md), [usage](../Upstream/USAGE.md), [reference](../Upstream/REFERENCE.md) and [Horizon README](../Upstream/Horizon-README.md): preserved upstream documentation and attribution. These describe upstream, not the current package's install and prefab generation workflow.

## Development and validation

Work from the current main, keep unrelated changes, and update the package source maps. Use the native samples and the actual runtime demos for regressions. With .NET SDK 8, the source compiler CLI can validate supported markup without Unity:

```sh
cd com.declarative.ugui
dotnet run --project Tools~/compiler-cli/DuiCompiler.csproj -- Samples~/Native/AudioBrowser.aui Samples~/Native/SettingsPanel.aui
```

For a typed runtime view, use the same compiler with the real workspace, runtime package theme, languages, icon names and nested component declarations (no Unity required):

```sh
# From the repository root
dotnet run --project "com.declarative.ugui/Tools~/compiler-cli/DuiCompiler.csproj" -- --runtime managed "com.declarative.ugui.managed/Samples~/Demo" com.declarative.ugui.managed "com.declarative.ugui.managed/Samples~/Demo/ManagedAudioRack.aui"
```

Use `udon` and the VRChat package for UdonSharp source generation. This uses approximate text measurements, not Unity/TMP or imported texture dimensions. It reports unresolved nested views, icons, translation keys and duplicate view names instead of compiling in an empty workspace.

### Automated source gates

The [Source validation workflow](../../../.github/workflows/source-validation.yml) runs on pushes and pull requests. It builds the actual compiler CLI and executes the existing portable NUnit fixtures, every native example/advanced template, and every shipped managed and VRChat gallery view through its actual workspace, including nested components and the Signal listening desk, on Linux and Windows using .NET 8. It also checks synchronized package versions, internal dependency compatibility and the canonical managed projection. Author metadata and documentation wording are not gates. No Unity license is needed.

Run the same checks locally from the repository root:

```sh
node --test "com.declarative.ugui/Tools~/validation/check-release.test.mjs"
node "com.declarative.ugui/Tools~/validation/check-release.mjs"
node "com.declarative.ugui.managed/Tools~/sync-runtime.mjs" --check
dotnet test "com.declarative.ugui/Tools~/compiler-tests/DuiCompiler.Tests.csproj" -c Release
```

The test project links the existing tests rather than maintaining a second compiler implementation. The reviewed golden code (derived from the upstream fixture) is intentionally not regenerated automatically; a mismatch fails the test and saves actual generated output for review. GitHub Actions retains TRX reports and any generated-code differences, including on failed runs. A green source gate does not qualify Unity object import, graphics or runtime behavior.

### Import performance

Native imports collect source paths, explicit artifacts and early scheduling prerequisites in one snapshot of the expanded document. Repeated sprite references and typography asset lookups are cached only within that import or writer instance; missing dependencies remain registered. Baked editor-only imports now defer geometry until real TMP metrics are available, so the same expanded and resolved tree is solved once rather than compiling it again. The shared layout solver also memoizes exact text requests within a solve, including per-language label measurements; the cache is discarded between solves. Compare a clean import and a forced reimport of the same sample in the same Unity project using the inspector's last import time.

The style resolver indexes selectors by literal class or tag (including the panel/div alias), and reuses sorted match sets for identical tag/class signatures. It still allocates independent resolved styles, applies inheritance and inline attributes per element, and retains declaration provenance. Successful value substitution/validation is shared within the resolver, including runtime rule lowering; invalid declarations retain their individual diagnostics. No resolved styles are shared between views or imports.

Prefab fingerprint generation now streams the existing UTF-8 serialization into SHA-1 using bounded buffers and reused style-key sorting scratch space. Controller signatures are inserted in one output construction. Compatibility tests compare the full old fingerprint serialization and controller text (both runtime targets), including Unicode at encoder boundaries. This is a compiler allocation optimization, not a change to generated runtime behavior.

Inline style declarations are parsed once per attribute during a compile and reused by binding inference and runtime rule lowering. Literal-only inline styles need no analyzer parse; syntax diagnostics still originate in the cascade, with per-attribute source positions. Procedural part projection allocates a resolved style only when the owner actually declares a matching recipe (including state-only recipes).

### Performance traces

Portable compiler traces use sequential named phase spans, Stopwatch wall time and current-thread managed allocations. Run three warmups and 15 measured compilations per view (no file output inside the timed loop). The total includes callback overhead; allocation totals exclude collector allocations between spans. Open the Chrome trace-event JSON in Perfetto or a compatible trace viewer. Medians are printed in the console. No timing thresholds are enforced on shared CI machines.

```sh
dotnet run -c Release --project "com.declarative.ugui/Tools~/compiler-cli/DuiCompiler.csproj" -- --trace ".ci-results/signal-trace.json" 15 --runtime managed "com.declarative.ugui.managed/Samples~/Demo" com.declarative.ugui.managed "com.declarative.ugui.managed/Samples~/Demo/ManagedSignalDeskDemo.aui"
```

This trace measures parsing, stylesheet loading, component expansion, cascade, analysis, index/rule lowering, approximate layout and code generation/hash. It does **not** measure real TMP, Unity hierarchy creation, runtime bindings, Canvas or GPU. Source validation retains JSON for managed Signal, virtual list, Udon Signal, gallery and virtual list.

For the actual Unity trace, use a licensed managed test project with the prepared Signal sample. Open Window > Analysis > Profiler, disable Deep Profile, enable CPU Timeline and UI modules and select Play Mode. Increase the frame history to cover the workload (e.g. 2000 frames). Explicitly run `ManagedImportedViewTests.SignalDeskPerformanceTrace` in Test Runner while recording; it labels idle frames, 120 unchanged text writes, 120 changing binding edits, width changes, disclosure, repeat filtering and reduced-motion navigation with `DuGUI.Trace.*` markers. Inspect the frames after each marker as well as the marker itself: Canvas/TMP rebuilds can be deferred to later in the frame. Save the recording to a .data file from the Profiler window. Capture native .aui reimports in the Editor/asset import worker profiler using the `DuGUI.Import.*` scopes for source read, compilation, dependencies, TMP validation/measurement, hierarchy and presentation baking. The runtime backend scope is inclusive of its own importer work. Compare identical view counts, viewport, graphics settings and interaction schedule; use a player/VRChat client trace for platform-specific claims. An editor-only trace is not a VRChat runtime benchmark.

For managed delayed-event costs specifically, run the explicit Play Mode test `ManagedRuntimeTests.SchedulerScalingTrace`. It schedules 1/10/50/200 callbacks per frame, for 150 frames each, using preallocated delegates and separate owners. Compare `DuGUI.Managed.Scheduler.Dispatch`, its nested `Compact` marker and GC allocations; `DuGUI.Trace.Scheduler.Enqueue.*` identifies the workload size. This is a scheduler microbenchmark, not a benchmark of 200 rendered views. The managed scheduler now scans the original due-event prefix once, consumes entries before invocation and compacts survivors once, preserving insertion order, cancellation during callbacks, inactive owners and next-frame scheduling. The Udon platform scheduler is unchanged. Neither this workload nor the Signal workload is run by the portable source gates.

The shared runtime skips cascade re-resolution for a repeated bound style value only if that property is still owned by the existing bound override. Raw box components remain updated; first writes, changed values and direct writes to the same property still re-resolve. The comparison uses exact components rather than Unity's approximate Vector4 equality. Single-result tag/class lookup scans to the first match without allocating the multi-result arrays; selector precedence, dynamic class masks and star-class exclusion remain unchanged. The managed projection is generated from the canonical source.

Baked runtime layout keeps a pending delayed-event reservation separate from the dirty bit. Explicit solves do not clear the reservation, and a pending event respects `SetAutoRelayout(false)`; enabling automatic layout flushes the accumulated dirty work. Identical size and absolute-edge writes do not invalidate layout. Rect application avoids redundant anchor/pivot writes and unchanged popup dimensions. Native fit grids/stacks continue their existing visible-view polling because their allocated widths may change independently of the root. The managed Play Mode test `LayoutWakeCoalescesAndRespectsManualBatching` checks solve counts, explicit solves, pending wakes, and NaN-to-auto edge/size transitions.

Repeat refresh preserves repair of externally changed row roots but only dirties baked layout on a real count, identity, or activation change. Identity retirement is shared with both input adapters: a retiring slot cancels its pending edit, closes an anchored popup/row-owned select and clears transient pointer state before reuse. Controller-owned same-index replacements use `InvalidateRepeatRows`; they need not resize or rebuild the repeat. Signal's filter calls it for slots whose actual track ID changes. Virtual window remaps still invoke the original callbacks (including forced same-window refresh), and stable scroll positions avoid duplicate transform writes.

Dynamic select label writes now have constant row-selection cost rather than calling the whole-capacity mark pass on each label. Selection/count/retranslation still reconcile marks. Populate a capacity of N options with N label calls plus one count/selection pass, not N scans of N marks. Input display and popup-size writes skip unchanged values.

For list and dropdown performance, explicitly run `ManagedImportedViewTests.DataRefreshPerformanceTrace` with the prepared Library, Virtual List and Mixer demos. It records 120 frames each of stable page updates, page navigation/rebinding, stable virtual windows, virtual jumps, option-label population and option capacity changes. The fixtures have six catalogue slots, ten virtual slots and four reserved options respectively. All three views remain loaded; compare matching workload phases. Separate tests check solve counts, row identity, pointer reset, same-index input invalidation, dropdown marks/labels and capacity; the VRChat proxy rejects late keyboard submissions. A real VRChat keyboard/ClientSim check remains required.

Theme flushes now index only declarations containing `var()`. The first flush records the actual variables consulted during substitution into compact template-indexed bitsets; subsequent writes intersect those masks and rebuild dependencies for affected templates, including nested fallbacks and runtime aliases. Even equal or invalid encodings refresh their dependencies. Dirty declaration flags are cleared through the previous touched list, and each element visits only the distinct changed property IDs (in the original order). Normal values continue to propagate beneath active state overlays, but only a changed winning visual value is applied, avoiding baseline-then-state double retargets. The rapid-theme-write instant policy applies equally to state targets. This uses ordinary arrays, with no serialized table format changes.

Runtime class changes now compare the former and new winning state overlays together with the normal cascade, rather than applying a normal value and immediately restarting the state transition. Removing the last matching state rule restores its normal target. Pointer/selection/enabled changes compare previous and next state winners per channel; unchanged targets are left alone, while direct API writes are reconciled and explicit force application remains for initialization and reduced-motion completion. Layout moves retarget only the offset channel, including normal offsets on elements without a state rule. Tests cover class removal during hover/press, unchanged shared channels, direct writes, and offset retargeting without unrelated tint updates.

Runtime style storage is now proportional to actual bound properties and potential state rules. The sparse override pool uses a per-element head array allocated on the first binding write, linked entries containing raw Vector4 components/count/property/next, and geometrically grown backing arrays. It retains the controller's overrides on class changes and repeat/template reuse, just as before. A tag's state-rule bucket bounds each element's packed capacity, still capped at 16; dynamic class changes can use any of those reserved entries. Star masks allocate only for authored star classes or explicit numerical star API use, and animation handles allocate only on the first nonzero-duration style tween. The serialized rule/layout table format and public limits are unchanged. For an ordinary view with no style bindings, the former four dense override arrays reserved 40 × (16+1+16+4) = 1,480 nominal managed payload bytes per element (excluding array headers); the new pool reserves none. With bindings, its nominal payload is 4 bytes per element plus 28 bytes per allocated entry, including the null link. These are array payload estimates, not Udon heap measurements. The full normal-value cache is deliberately retained for cascade, inheritance, layout and direct style operations.

Native typed prefab building now requests a topology-only layout table. It retains parent/sibling links, flags, size kinds, growth/alignment and root dimensions for dynamic creation and inheritance, but omits the baked solver's numeric geometry and per-language measurements. Baked views still use the complete table. This saves 100 + 16 × language count bytes of nominal numeric array payload per native element before serialization overhead (116 bytes at one language). Optional input metadata and all-zero static utility masks are emitted as empty arrays when unused; old prefabs with full arrays remain supported. The builder stamp is bumped so preparation refreshes the serialized representation without changing generated controller signatures. Template occupancy now reserves only actual template capacity and none for ordinary repeats, rather than 64 flags for every repeat. Destroying a created row retires its input/popup identity before parking. Native pool interaction coverage exercises separate template capacities, reuse and out-of-range queries; the portable topology test protects the layout inputs needed by native creation.

Fresh imports omit unused visual objects without changing logical element or signal indices. SDK-free native plain panels with no background, state recipes or motion no longer need a transparent Image/CanvasRenderer; existing scene graphics are retained on regeneration. All fresh hidden scrollbars omit the track, sliding area and handle while keeping the scroll viewport, hit surface, clipping and content fitter. Regenerating a scene can hide/re-enable an existing scrollbar without destroying its references. Typed progress indicators use their root as the fill's parent, matching the SDK-free writer, while retaining the normal Slider value API. A hidden scrollbar removes three GameObjects and eight components (three RectTransforms, two Images, two CanvasRenderers and a Scrollbar); the progress path removes one helper GameObject/RectTransform. Actual native scroll and control geometry must be qualified in Unity. The importer and runtime builder stamps advance to refresh these representations. Generated part lookup no longer allocates LINQ result arrays; distribution gaps are merged in one ordered pass.

Runtime imports select custom typography on the resolved compile result before the one layout solve, avoiding a second parse/cascade/analyze/codegen cycle and ensuring the measurer sees the same node/style instances as the builder. The original default-metrics and preview cache path remains available; host-selected results are not cached under its key. TMP measurement cache keys use exact typed values and the original string rather than formatted concatenations. Unwrapped text reuses its measured height, and disposing a custom measurer releases the shared probe without scanning all editor GameObjects; historical probe cleanup stays on reload/shutdown.

Typed import dependency registration distinguishes source invalidation from artifact ordering, as the SDK-free importer already does. Missing/implicit inputs, broad fallback font/chrome/icon sources, and controller source files remain tracked; no blanket artifact dependency is declared for the recursive TMP settings/font graph, theme or unused chrome. Explicit references and the prepared program still receive artifact tracking; early-scheduled assets are not registered twice. A nested child's imported artifact is tracked when the parent attempts to consume it, including while the child awaits preparation. Conservative source dependencies and import isolation remain unchanged. The importer stamp advances so existing views receive the updated dependencies. The standalone compiler test compares the selected-metrics result and controller signature to the original single-measurer path; actual import warnings and nested preparation need Unity qualification.

Preparation analyzes the pending dependency graph against one fresh workspace scan per synchronous batch, rather than rescanning the world for every parent and child. Generated script writes still finish before Refresh, Udon compilation, and child-first prefab import; actual imports retain independent invalidation. Nested scheduling deduplicates pending paths and indexes ready children by view name while retaining the previous ordering and cycle detection. Within a compile, linked sources and child descriptions share a single text read snapshot; host-selected (non-cacheable) compiles skip the SHA1 work needed only for cache entries. Image intrinsic metrics are cached from imported sprite rectangles, not decoded binary PNG text; a cached compile verifies dimensions and replays image dependency paths on hits. The editor regression changes a real imported sprite's dimensions and checks both invalidation and updated layout. No cross-batch assumption about the workspace or asset contents is introduced.

### Licensed Unity qualification

Use separate Unity 2022.3 test projects for base-only, managed/LitMotion and VRChat configurations, with the packages under test installed from the same commit. Import TMP Essential Resources and add the relevant package names to `Packages/manifest.json` under `testables`. Close the Editor before invoking batch tests. For example, from the repository root:

```sh
node "com.declarative.ugui/Tools~/validation/run-unity-tests.mjs" "<Unity executable>" "<test project>" EditMode
node "com.declarative.ugui/Tools~/validation/run-unity-tests.mjs" "<Unity executable>" "<managed test project>" both
```

The runner preserves Unity XML and logs under the test project's Logs/DuiTests directory (or a new explicit results folder), rejects failed/empty results and never modifies the package manifest or license. Run EditMode for a base-only or VRChat import project; run PlayMode too where runtime test assemblies are installed. Do not use a production world as the disposable test project. Actual TMP rendering, resizing, first-time sample import, interactions, imported object identity and UdonSharp preparation still require the checks in [Validation](../VALIDATION.md); real VRChat client interaction remains separate. No cloud Unity runner or license is configured by this repository.

Use a single coordinated version for all four packages; preserve dependency pins, provenance, and user-owned sample copies. Keep historical validation receipts and implementation discussions here, not in the user README. User-facing docs should explain how to accomplish a task with the current release.
