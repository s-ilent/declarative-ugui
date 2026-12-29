# Upstream restoration and connection audit — preview.9

Baseline: the supplied pinned AUI and Horizon source archive, compared with preview.8. This is a source-level audit, not a claim of observed Unity behavior. Every original Runtime C# file is restored byte-for-byte. Original Editor source files are either active (some adapted) or retained as exact archival references under the optional package's UpstreamReference~. The former sidecar importer, sidecar build queue/status and metadata assets are replaced by the existing ScriptedImporter and preparation queue; they must not be compiled alongside it. All original editor C# test filenames are retained across the two packages.

| Upstream capability | Original runtime/solver import path | Native runtime path | SDK-free path |
|---|---|---|---|
| Parser, cascade, schema, components, templates | Original full compiler; not AuthoringOnly | Same compiler | Existing authoring subset |
| States, class changes, rules, visual transitions/easing | Original AuiView partials, compiled rule tables and generated hierarchy | Original visual rules; geometry-changing states diagnosed; native groups own geometry | Static styles only |
| Dynamic layout | Original solver and serialized node/layout tables | Native groups, solver disabled; bound or advanced geometry rejected; runtime geometry mutation API not qualified | Native flow or static bake |
| Pages, tabs, modals, overlays | Original builder and AuiView runtime tables | Advanced pages/modal/overlay geometry rejected; use solver | Not connected |
| Bindings, typed events, signals, conditional elements | Original codegen, source writer, AuiSignal and Udon program heap | Same dispatch mechanism, subject to native geometry restrictions | Ordinary Unity controls and manually wired UnityEvents only |
| Repeats, lists, pooled elements, empty states, selection | Original builder and runtime tables | Original repetition construction with native group flow; not exercised | Static template expansion only |
| Controls (buttons, toggles, slider, select, input, picker, icons, tabs) | Original control builders and callbacks | Original builders; select rejected due to popup geometry | Basic static controls, prefab inputs |
| Nested runtime views, attachment | Original component build and runtime tables; children use imported component assets; attachments require world output | Nested runtime views rejected | Static prefab reference only |
| Language, theme, settings, font baking | Original host and runtime services, original resources; font inputs supplied by user | Same services | Optional literal text and TMP typography |
| Editor tooling, preview, code generation, hooks | Restored original tooling with import/preparation adaptations; preview and hook behavior not qualified | Preview may not reflect final native group geometry | Existing inspector and scene authoring |
| Typography extensions | Default font, named families, TMP materials, measured custom font layout integrated at source; runtime style changes unqualified | Same initial typography | Preserved from preview.8 |
| Imported prefab and dependencies | Single .aui importer; original builder generates tree/tables/heap, preparation writes only required C#/program inputs | Same | Existing importer preserved |
| Stable references/overrides | Imported object identity not verified; materialized nested views rather than guaranteed nested prefab links | Same | Existing regression tests retained; Unity reimport tests not executed here |

## Connection evidence

`ViewImporter` discovers `ImportedRuntimeBackend` from the optional assembly. It invokes the full `AuiEditorEnv.Compile`, the original `AuiSourceWriter` and `AuiProgramAssets` are used by the external preparation queue, and `AuiPrefabBuilder.BuildImported` calls the original tree construction, table filling and final UdonSharp serialization/heap audit. The original runtime sources are not replaced with a second state or event system. Native hybrid mode applies the existing Horizon-derived layout groups to these same built nodes and disables the custom layout solver. The generic editor-only hierarchy writer remains separate because its output must contain no Udon dependencies. It is not a full standalone managed runtime.

## Outstanding verification and restrictions

No Unity executable or C# compiler is available in the build environment. No C# build, imported prefab output, Udon heap execution, rendering, interaction, fileID/override test or gallery self-test has been executed. Import-worker support for UdonSharp proxy serialization and asset dependency cycles is a particular risk. Original SDK gallery and tests are included for qualification, not represented as passing. Native dynamic layout, advanced controls and the SDK-free runtime are not at full upstream feature parity. PML has not been used to add features before parity qualification. No sidecar prefab generator, migration tool or scene-reference importer field is included.

## Preview.10 follow-up

See [Runtime qualification](RUNTIME-QUALIFICATION.md) for the fixes to sample bootstrap, nested dependency preparation, serialized parent routes, language table updates, and native preview. Original Runtime C# files remain byte-identical. Native advanced geometry and SDK-free runtime parity remain incomplete; the status table above is not a test report.

## Preview.11 Horizon integration

See [Horizon audit](HORIZON-AUDIT.md). Shared AUI sprite chrome, native scrollbar, fill layers and literal SDK-free Slider/Toggle are now wired into their appropriate builders. Original runtime remains unchanged; no claim of complete parity.
