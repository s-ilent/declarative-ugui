# Runtime qualification

For the coordinated 0.4.0 package version, begin with the [current validation checklist](VALIDATION.md#040-qualification-checklist). Both typed runtimes now have native layout, scoped presentation components, contextual menus, history and animated visibility support, with documented constraints. The earlier records below describe their original preview revisions; they are not evidence of 0.4.0 import or client execution.

## Historical record — preview.10

Preview.9 imported without errors and the static examples rendered correctly in the user's Unity project. That verifies the base import/render baseline, not the Udon runtime.

This pass addresses source-level integration blockers found while following the original gallery from sample import through the original AUI source writer, program preparation, nested prefab construction, serialized Udon heap, and scene services.

- All twelve original gallery handwritten scripts remain byte-identical to pinned AUI. They are shipped as `.cs.txt` sample author templates so importing the sample does not compile incomplete partial classes. The source writer copies author logic only when the author's `.cs` does not already exist; the queue refreshes the whole dependency set together.
- The preparation queue follows nested view dependencies, even when preparing only the parent. An unfinished code/program or nested dependency is informational pending state, not an import error; a malformed view remains an error. A reload discovers pending assets, and failed prefab production is reported rather than counted as a successful build. This does not guarantee that import workers support the original UdonSharp serialization APIs.
- All nested views (including parked repeated template instances) now have their parent route copied into the Udon heap. Previously only typed non-template children and mask-bearing children were copied.
- Restored upstream language-service synchronization after successful builds. Scene services still require explicit scene creation via the original editor tools. Neither service is stored on importer settings.
- Native runtime previews now use the same native group application as imported runtime assets. A compact native qualification view reuses the original runtime's sliders, toggle, conditionals, states, event routing and repeat APIs.
- The serialized runtime prefab audit reads imported assets and backing heaps, rather than assuming code presence implies functional integration. Real Unity tests exercise the imported sample hierarchy, control identity, resizing and pixel rendering.

## Qualification status

| Check | Status |
|---|---|
| Preview.9 base package import and appearance | Confirmed by user |
| Preview.10 packaging, source retention, metadata and XML integrity | Checked outside Unity |
| Runtime sample source/program preparation and actual imported prefabs | Tests provided; not executed |
| Serialized Udon heap and persistent event wiring | Audit provided; not executed |
| Actual imported runtime layout, render pixels and reimport IDs | Unity tests provided; not executed |
| Original gallery in VRChat, including motion/input and player attachment | Not executed |
| Native dynamic geometry, nested runtime views, native pages/modals/selects | Still incomplete |
| SDK-free equivalent of AUI's runtime | Still incomplete; base package remains SDK-free static authoring |

No migration tooling, generated prefab sidecars or scene references on importer assets added. The package does not claim full upstream runtime parity. See the original gallery's sample README for the precise editor and runtime qualification procedure.

## Atmosphere controls iteration follow-up

Current main separates generated controller signatures from prefab hashes, compares the generated file and compiled Udon program, provides the original AUI preview without controller preparation, and ships AtmosphereControlsDemo (bound selects, slider, toggle, tabs and fractional text). World Canvas remains serialized as 0; Component remains 1. Existing runtime Canvas paths are deliberately not renamed automatically. The wrapper is <View> World; new samples can explicitly use <View> Canvas. Changing an existing child name can affect local fileIDs and scene overrides.

The preparation queue retains requests until completion, including across domain reload, retains the bounded wait for Unity's C# assembly and avoids a redundant prefab import when already ready. DUI304 is ordinary pending; DUI303 is a missing/mismatched compiled program after attempted preparation (virtual-repeat validation now uses DUI306). A compiler error is separately reported. Dependencies are tracked as sources even when absent, plus artifacts when present. The inspector retains generated binding/handler and dependency information.

Run **AUI / Benchmark atmosphere control iteration** after importing the optional Demo sample. The scratch fixture records time to ready, last import time, observed C# compilation starts, explicit AUI Udon compile batches and generated source hash/timestamp for cold preparation, text/style edit, layout edit and real binding edit. Visual edits are direct imports, not forced Prepare calls. The brief post-ready observation window is excluded from elapsed time. Other editor activity can contaminate counts; this does not claim to observe UdonSharp's own independently scheduled compilation. Inspect Console and profiler for those. No actual Unity measurements are available here.

TMP measurements round the actual preferred string and line metrics up in layout units; the native label floor and baked undersize diagnostic use actual text as well as Mg. Deliberately undersized fixed rows require author action. The real atmosphere fixture includes fractional font size, character-count and pixel checks at three Canvas scales. No Unity tests were executed here.

Option object identity remains parent-scoped with explicit IDs preserved. FindSelectOptionByElement(E_SELECT, "value:example") restores a selection using the same identity rather than its changing ordinal; id:, key:, and label: are supported. Existing int bindings and handlers retain their semantics. This does not automatically persist Play Mode selections or remap arbitrary user-authored numeric defaults. The atmosphere fixture initializes its bound selects by identity. Existing copied author scripts are never overwritten.

Validation: repository source review and guarded patch integration only; Unity, TMP rendering, Udon compilation, reload/resume and before/after benchmark execution remain unverified.
