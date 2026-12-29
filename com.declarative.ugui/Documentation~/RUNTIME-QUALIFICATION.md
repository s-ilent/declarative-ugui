# Runtime qualification — preview.10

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

No PML extensions, migration tooling, generated prefab sidecars or scene references on importer assets added. The package does not claim full upstream runtime parity. See the original gallery's sample README for the precise editor and runtime qualification procedure.
