# Horizon integration audit — preview.11

Compared pinned Horizon GUI `62df6c2478b0804788a4d6fc4565d0a501cbde7e` against preview.10 and the pinned AUI tree. AUI remains the single authoring language, compiler, layout solver and optional runtime. No Horizon parser, compiler pipeline, runtime assembly or project-specific dependencies are imported. The following is a source integration audit, not a passing Unity test report.

| Pinned Horizon implementation | Previous Declarative uGUI gap | Result and connection |
|---|---|---|
| `Editor/HorizonGUIFactory.cs`: row, column, grid | Already adapted in native backend | Retained `HorizonLayout.Flow/Grid`, same AUI cascade, no extra layout engine. |
| Factory `CreateScrollableColumn` | Masked scroll content without scrollbar | Adapted track/sliding area/handle and auto-hide-expand behaviour into `HorizonLayout.ScrollbarChrome`. Called by static `HierarchyWriter` and native original-runtime `AuiPrefabBuilder`. Explicit hidden option; viewport reserves a gutter. |
| Factory `CreateSlider`, `Editor/Parsing/HorizonCompiler.cs` `BuildToggle` | Static SDK-free controls needed authored prefabs | Adapted native Unity Slider and Toggle geometry and wiring in `HorizonLayout`; emitted by `HierarchyWriter` with literal initial values. Original AUI runtime controls/bindings unchanged. No second runtime. |
| Compiler ignore-layout stretch | Native flow did not allow composition layers | Existing AUI `anchor: fill` connects to `LayoutElement.ignoreLayout` and padded stretch anchors in both native writers; source ordering is retained. No new markup or arbitrary CSS absolute layout. |
| Factory image surfaces / rounded visuals; runtime raw image shader | Static writer lacked AUI's existing radius/border sprite handling and raw textures | Reused original AUI sprite assets and selector in `AuiChrome`; static native/baked paint and border overlay, runtime builder uses same artwork. `rawimage src` attaches actual Texture/RenderTexture; original runtime texture binding retained. No Horizon-specific shader. Static raw masks/UV bindings are not supported. |
| Compiler icon/button composition | Original runtime composition and prefab references already available | Preserve those paths; SDK-free literal button and toggle labels remain limited. No alternate widget hierarchy language. |
| `Runtime/Core/HorizonDataGrid.cs`, `HorizonGridItem.cs`, `HorizonSmartSlot.cs` | Horizon pagination/pooling is not identical to AUI repeats | AUI original repeat/pool/template and page systems retained. No second data-grid or slot runtime. Automatic Horizon-style pagination/data-grid API not ported. |
| `HorizonGUIManager`, `HorizonGUIModule`, `HorizonEventCaller`, `HorizonChannelController`, authoring field injection | Different runtime/module lifecycle | Retain original AUI typed signals, event dispatch and serialized bindings. Horizon-specific field injection/module/channel API not copied. Ordinary native UnityEvents remain available. |
| `HorizonResourceMap` and editor importers | Global resource-name workflow differs from local references | Keep AUI asset paths and ScriptedImporter dependencies, including named built-in AUI sprites. No separate resource-map asset or generated prefabs. |
| Runtime Services, Integrations, Horizon-Dashboard, player/camera/world services, glass shaders | Project-specific systems and effects | Excluded: not general AUI authoring functionality, and glass/render pipeline adds avoidable dependencies. Existing AUI shaders/runtime remain. |

## Implementation boundaries

- Native wrapping remains uniform grid cells; advanced positioning, state geometry, bound layout and arbitrary dynamic layout stay on the original AUI solver. SDK-free dynamic state/bindings still lack a managed runtime. Original 17 runtime C# sources are unchanged.
- Native slider literal `step` is 0 or 1; arbitrary stepping is original runtime functionality. Text inputs, pickers, dropdowns and advanced original-runtime controls retain their existing paths/limitations; no claim that all Horizon UI elements have identical static equivalents.
- Original AUI sprites moved from the optional package to `Packages/com.declarative.ugui/Sprites` (same files and GUIDs), so SDK-free authoring can use them. Explicit old string paths to those package files need updating. No migration code. Both builders share the art and no generated texture assets are written by import.
- Original MPL-2.0 and Apache-2.0 notices retained. `HorizonLayout.cs` identifies the adapted factory/compiler source. See the source maps for hashes and status.

## Real example qualification

`Samples~/Native/AudioBrowser.aui`: seven real template rows, clipped viewport, drag/scroll linkage, existing button and prefab references, rounded styling. `SampleTests` checks the actual imported prefab, scrollbar handle/viewport sizing, scroll movement and its linkage to the real list.

`Samples~/Native/MonitorPanel.aui`: local authored waveform texture, overlapping content-box layers, AUI rounded sprite/border, actual Slider and Toggle. Tests instantiate the imported sample, check overlay ordering and sizes, assert resize reflow, exercise Slider and Toggle events and visual handle movement. Rendering test uses that same sample, not an unrelated generated test panel.

`NativeHud.aui` and `BakedCard.aui`: retained native grid and original static solver samples with geometry regression coverage. `Samples~/Demo/Views/Gallery/NativeRuntimeDemo.aui`: actual original AUI repeat/binding sample with a scrolling list; runtime gallery tests check imported control connections. Original upstream gallery logic unchanged.

Run the EditMode suites and original gallery self-test in Unity. No Unity executable or C# compiler is available in the packaging environment; no actual rendering, interaction, compilation, or reimport tests have been executed for preview.11. Static checks are recorded separately in STATIC-CHECKS.txt. Preview.9 import/render was confirmed by the user, not this revision.

## Integrated main follow-up

Corrected the shared native scrollbar thumb and static slider thumb geometry. Unity drives the handle anchors but does not clear the RectTransform's size/position offsets; the default scrollbar handle could exceed its track, and a slider thumb could inherit the row's height in addition to its specified diameter. The scrollbar now has zero offsets, and the slider's centered slide area sets the cross-axis diameter using the upstream factory's zero-extra-height handle approach. No extra components, runtime behaviours or imported asset identities change.

The actual AudioBrowser sample regression now checks thumb containment and proportional size at both ends, and checks that the viewport recovers its gutter when a larger Canvas makes all rows fit, then restores the scrollbar when resized back. MonitorPanel checks the slider's thumb and filled track at minimum, midpoint and maximum, before and after a Canvas resize. The original AUI native runtime sample also checks the shared scrollbar's serialized offsets. These are Unity test sources, not executed test results.

## Native text and selection controls

The base package now lowers existing AUI input/select/option grammar to TMP_InputField and TMP_Dropdown. Literal input value, placeholder, maxlength and disabled, and the select's zero-based initial value are supported. Option labels are data, not separate imported objects. This uses the existing compiler, typography, stable control IDs, shared AUI chrome and UnityEvents. Original VRChat keyboard, URL input, select bindings and Udon runtime are unchanged. Native runtime hybrid parity, color pickers, per-option styling and popup placement in clipped/nested canvases remain separate qualification work. These controls are not supported by the static baked backend.

SettingsPanel.aui exercises two native text controls and a five-option dropdown in a responsive audio settings form. EditMode tests verify defaults, placeholder, viewport, dropdown template and scroll links, value events and resizing. Actual keyboard entry, opening/closing and scrolling the dropdown, pointer interaction and rendering require Unity Play Mode qualification; no Unity executable or C# compiler is available here.

## Integrated runtime follow-up: large lists

The optional AUI runtime now offers fixed-capacity paging and opt-in fixed-height continuous virtualization over the original repeat table, generated item setters and row signals. Virtual repeats use the existing native ScrollRect and two LayoutElement spacers to represent off-window rows. This is an AUI extension, not an import of Horizon's parallel grid runtime; the controller owns data identity and binds the current window. See NativeLibraryDemo and NativeVirtualListDemo in the optional Demo sample. The virtual implementation deliberately limits viewport/row geometry and physical extent; no variable-height virtualization or measured performance claim is made.


## Responsive nested component milestone

Compared the actual package against the manifest pins: [AUI 6f56079 layout solver](https://github.com/TheArmagan/AUI/blob/6f5607989f43731e590625022d8177a52391fd71/Core/Resolve/AuiLayoutSolver.cs) measures nested view declarations and distributes growth and shrinkage; [Horizon 62df6c2 compiler](https://github.com/Ibirtem/Horizon-GUI/blob/62df6c2478b0804788a4d6fc4565d0a501cbde7e/Editor/Parsing/HorizonCompiler.cs) maps width, height and flex-grow to LayoutElement. The native hybrid previously discarded the host's flex allocation at every nested component boundary. Native children already use stretched content and ordinary Unity layout groups; reuse those and HorizonLayout.SetLayoutSize instead of introducing another solver.

Native children (Component output, same runtime integration) may now omit size, grow/shrink, specify minimums, or use different fixed dimensions at their usage site. Their own declaration supplies preferred dimensions. Auto-size controls also retain cross-axis stretch after intrinsic measurement. Baked and parked children remain fixed-size; invalid combinations receive a source diagnostic. Child declaration/backend contributes to the bake hash but not generated C#.

General percent sizing, margins, max constraints, variable-sized wrapping and runtime geometry rules remain diagnosed native limitations. Horizon grid/pooling and channel systems overlap existing AUI repeats, templates and pages; no duplicate runtime is introduced. This is a source audit and implementation, not Unity qualification.


## Native anchored overlays

Reused the existing native HierarchyWriter overlay placement and the pinned AUI LayoutAbsolute edge precedence, moving the geometry to HorizonLayout for both importer paths. The native runtime now accepts ordinary fixed-size, edge-pinned, centered and percentage overlays within view/panel/div/page/modal hosts. Percentages refer to the parent content box, not the outer rect: asymmetric padding is incorporated into each anchor offset. RectTransforms and ignoreLayout express the geometry without a runtime behaviour. Grid overlays no longer supply or participate in the uniform cell size.

NativeChannelStrip now demonstrates a binding-driven meter with an independent 75% reference mark. Resize NativeAudioRack in preview and check that both meters and their markers move together. The authoring-only backend uses the identical affine anchor lowering. Percentages in ordinary flow, intrinsic-only absolute sizing, arbitrary min/max constraints and dynamic geometry still require the baked solver; authors must leave enough space for opposing fixed offsets at their intended minimum canvas size. No Unity execution in this pass.


## Horizontal native scroll

Horizon CreateScrollableColumn is the shared implementation basis. Extend the existing ScrollRect/ContentSizeFitter/scrollbar construction rather than porting a separate carousel runtime. The existing AUI flex-direction selects the scroll axis: row is horizontal, column is vertical. Both axes use a masked viewport, preferred size along the scroll axis, stretch across it, and a leading-edge pivot. Auto scrollbars reserve their gutter; hidden scrollbars retain scrolling. Native authoring regeneration reuses the same viewport, content, scrollbar, and control objects, clearing stale axis references when switching direction. No new runtime scripts or SDK dependencies.

NativeLibraryDemo now has a horizontally scrolling filter strip with the existing bound result count and catalogue actions. MonitorPanel demonstrates a wide gain control and mute in the authoring-only backend. Resize the previews, exercise wheel/drag and the scrollbar, then change flex-direction on a scroll and reimport. Vertical virtual repeats still require a fixed vertical viewport; arbitrary two-axis scroll, horizontal virtual repeats and wrapping inside a scroll remain unsupported. Native runtime horizontal children may not grow along the unbounded axis. Source projection verified separately; Unity import and interaction require a Unity installation.


## Bounded native flow and intrinsic sizing

Native max-width/max-height now lower to normal LayoutElement constraints for two cases: an explicit preferred length without growth on that axis, and an auto-sized stretched cross axis. The latter uses the maximum as preferred size with zero flexibility, so Unity's cross-axis allocation clamps the available size between minimum and maximum. The former clamps the authored preferred size, optionally shrinking towards its minimum. Both paths share HorizonLayout.LimitFlowAxis and NativeAuthoring.ValidateFlowSizing. General caps on main-axis flex distribution, auto intrinsic caps without stretch, dynamic constraints, margins and in-flow percentages still need the baked solver. No new runtime layout component is emitted.

The runtime importer also stops feeding the original solver's already-allocated rect into native controls as their preferred size. It uses the intrinsic measurement instead, so the authored canvas size no longer becomes the minimum for an auto-width growable control. Explicit size, stretch and shrink remain independent. Slider minimums protect auto-size thumbs unless an explicit minimum is supplied.

NativeAudioRack caps its shared header, channel bank and monitor section at 640 units and uses a bounded shrinkable monitor slider. MonitorPanel shows a 420-unit cap on a stretch-width signal display. Resize the actual Unity Canvas or live native preview to compare narrow and wide layouts. These are source-level changes; Unity compilation and layout remain unexecuted here.


## Native clipping and scroll preview

Runtime panel/div nodes accept clip="true" or clip="false", including in native and baked layout. This is the same opt-in rectangular clipping used by native authoring; no new shader or runtime behaviour. The builder emits a standard RectMask2D on each opted-in element, including repeat instances. Scroll viewports already have a mask. The root, nested component wrappers and special control chrome are deliberately not additional clip hosts. Custom materials must support Unity UI rectangular clipping. NativeChannelStrip clips its deliberately overlong meter reference marker.

AUI Preview now enumerates the actual active ScrollRect instances in its built hierarchy (including nested components), exposes leading-edge normalized scroll positions, and preserves positions across valid rebuilds for matching hierarchy paths. Resizing and scrolling the preview do not write source or controller files. Inspect NativeLibraryDemo's horizontal filter strip and NativeVirtualListDemo's vertical viewport at narrow widths. Preview scrolls the baked sample content only; it does not execute runtime virtual-list callbacks or simulate application data. Unity import, clipping, editor interaction and VR pointer qualification remain unexecuted.


## Contextual runtime tooltips and native control chrome

Runtime buttons accept the existing composite tooltip syntax (last decorative panel/div child, fixed positive dimensions). No animate attribute or managed SDK is required. Shared validation and HorizonLayout.Tooltip place the same relative anchors as native authoring. The original Udon-backed view reuses its existing pointer signal, with optional delay, non-interactive overlay, and viewport fitting while visible. Native and baked layouts share the tooltip wiring; the baked layout continues to solve the tooltip's descendants while its root anchors belong to the tooltip. Cancel on leave, press, hide, disable, page/modal changes, selection popup opening, and recycled subtree invalidation. Old prefabs without tooltip tables remain valid. Clipping/scroll ancestors remain disallowed. Preview offers a show-tooltips switch; this is geometry inspection, not hover timing or viewport fitting simulation.

Procedural parts already exist in the slider/select pipeline; retain the recipes and state tables. Correct slider handle perpendicular stretch and provide a full control hit region. Regenerate Selectable state tints on visual-only changes, reset removed select part materials, and use selected tab chrome on the existing native page navigation gate. Tab strips and pages hosts accept the same procedural panels as their children. NativeNavigationDemo exercises a delayed runtime tooltip, procedural tab strip and select; PageGuide uses native selected-state chrome. No separate layout, shader or presentation state machine.

Qualification procedure: prepare NativeNavigationDemo in the original VRChat integration, hover the confirmation button, leave before and after the delay, press, resize, switch tabs, and open a modal/select. Verify the tooltip never captures the pointer or remains open after the source is hidden. In PageGuide, verify the selected skin follows the actual page. In ProceduralRuntimeDemo, drag the styled slider and check its circular thumb and select option colors. Unity compilation, UdonSharp compilation, VR interaction and actual incremental import are unexecuted here.


## Transactional live preview and inherited chrome

The live preview now collects nested source diagnostics, validates child runtime imports with their own importer options, and reuses the compiled child per instance. It stages the replacement tree before discarding the previous tree, preserves scroll positions, reports a failed build in the diagnostic panel, and retains the last valid preview on invalid source or build errors. Procedural material recipes shared by surviving preview Images remain alive until no preview references them. The theme's legacy sprite-backed selected tab becomes a tint for procedural tabs; authored sprite swaps still fail validation. This matches the existing runtime rule that procedural Images ignore sprite replacement.

Qualification: open NativeAudioRack, introduce a syntax error in NativeChannelStrip or a linked stylesheet, and verify both old channel strips remain visible with the child diagnostic. Correct the error, then resize and scroll the preview; check the replacement and material cache. Check a procedural tab using the inherited default selected state. Unity execution and asset-import qualification remain outstanding.


Popup preview pins now use authored node IDs rather than document indices; anonymous controls retain an index fallback. The live preview reuses unchanged compiler results between edits and does not force the import transaction's cache invalidation for every nested child. SVG changes trigger rebuilds and watcher directory paths retain case on Linux. The Udon serialized-prefab audit now checks optional tooltip tables, ownership, initial visibility, geometry gates, and persistent enter/exit listeners. A compiler regression covers the inherited sprite-backed tab selection tint without accepting an explicit sprite swap. These checks require Unity to execute.


## Native margins and percentage cross sizes

Ordinary flow items with a fixed positive main-axis basis can use nonnegative margins and a percentage on the cross axis. For example, a child of a vertical container can use `width: 90%; height: 30; margin: 4 8`. A horizontal container supports the corresponding percentage height. The layout group allocates a transparent slot; the original element keeps its ID, native control, graphics and listeners. The inner anchor span is the percentage of the allocated parent content box, including its normal cross-axis alignment and asymmetric margins. Fixed margins also work with fixed or stretch cross sizes. Only elements requiring the feature receive a slot. There is no extra runtime script or solver. In editor-only scene authoring, activate/deactivate the generated slot when manually hiding an element; authored hidden state updates both. The runtime's existing visibility API and cascade update the inner and outer objects together, and native insertion resolves slot sibling order.

Main-axis percentages, negative margins, percentage min/max, grids, special page/tab roots, repeated/parked templates, nested view roots, and independently animated slot owners remain unsupported. Auto-sized parents must obtain their cross-axis extent from explicit size, stretch or growth. NativeAudioRack's reusable channel strips now exercise a percentage-width clipped meter, fixed margins on the mute toggle, and a conditional status with a margin. MonitorPanel demonstrates the same native slot in the editor-only backend. Serialized Udon heap audit checks slot ownership, visibility and layout gates. Compiler and actual Unity geometry regression fixtures cover validation, resize and cross alignment; Unity execution remains outstanding.


## Intrinsic native margins and dependency inspection

The pinned AUI solver (`6f560798`, `AuiLayoutSolver.cs`, flow measurement and placement) includes margins in main and cross measurements; Horizon's pinned compiler (`62df6c2`, `HorizonCompiler.cs`, LayoutElement sizing) leaves intrinsic sizing to Unity. The previous native flow slot copied only serialized LayoutElement numbers, so it could not safely wrap an intrinsic label or content-sized panel. Integral margins on otherwise intrinsic ordinary flow items now use the existing slot's single-child HorizontalLayoutGroup and RectOffset padding, with the outer LayoutElement deferring measurement to the group. This forwards native intrinsic measurements without a new runtime script; fixed/fractional and cross-percentage slots retain their anchored lowering. The same helper is used by native authoring and both optional runtime integrations. Reimporting between modes resets group padding and layout ownership; editable regeneration records the group for Undo.

NativeChannelStrip demonstrates margins on a bound, growable channel caption and conditional intrinsic status inside NativeAudioRack; its managed counterpart uses the same sample projection. MonitorPanel uses intrinsic margins on the scrollable gain label. Main-axis percentages, fractional intrinsic margins, repeat/parked slots, nested view roots and animated slots remain diagnosed limitations. No variable-size grid wrapping or second layout solver is introduced.

The base inspector lists authoring dependencies (including unresolved links) and import duration for both runtime and authoring-only views. The importer version invalidates cached native hierarchy artifacts. Preview uses the existing runtime native builder, sharing the same slot lowering. Qualification: prepare the mixer, change caption and mute state, resize the Canvas, then switch margin declarations between fixed and intrinsic sizing and reimport; check retained control identity, padding, scroll width and Undo in editable authoring. Source inspection and a Unity regression fixture are not Unity execution; rendering, UdonSharp serialization, actual layout and interaction still require qualification.


## Native space-between distribution

The pinned AUI solver (6f560798, AuiLayoutSolver.cs, main flow) reserves the authored gap, allocates surplus to growable children first, and distributes remaining surplus equally between visible children. Horizon's 62df6c2 compiler uses standard LayoutElement allocation. Native flow now lowers space-between to the existing Unity Horizontal/VerticalLayoutGroup plus transparent flexible LayoutElements. The native group spacing becomes zero; each participating gap carries the authored minimum, so no extra space is introduced before the first or after the last visible child. Growing children take precedence. Fixed or intrinsic sizing, existing margin slots, overlays and shrink constraints are retained.

The original runtime's SetFlowActive path updates gap visibility and flexibility when a bound child is shown/hidden; it only visits the affected sibling chain and does not solve geometry. The managed runtime is projected from that same implementation. Preview uses the same native gap lowering with its initial visible children. Editable authoring retains generated gap identity by child ID, removes stale gap objects after regeneration and supports Undo. Static authoring requires source reimport for changes to child membership; manual scene hierarchy edits do not automatically update distribution. Runtime CreateElement destinations exclude space-between hosts; repeats and parked templates need a normal containing flow. Main-axis percentages remain unsupported in general native flow.

NativeAudioRack shows a conditional Music muted chip between title and Reset mix; its monitor row exercises growth taking priority over surplus spacing. SettingsPanel has fixed-preferred, shrinkable controls aligned at the right edge with responsive gaps. Regression fixtures check the actual settings sample and editable regeneration (including hidden items and an overlay). The serialized Udon audit checks gap adjacency, ownership and initial activation. No Unity or UdonSharp execution is claimed.


## Native main-axis percentage partitions

The pinned AUI solver (6f560798, AuiLayoutSolver.cs, LayoutFlow) resolves percentages against the parent content extent before adding margins or gaps. Simply assigning native flexible weights changes that meaning whenever fixed siblings or gaps exist. The new shared anchor lowering instead computes the prefix sum of each fixed-membership partition as fraction * content extent + units. Asymmetric padding, row/column direction, fixed and percentage siblings, cross-axis stretch or explicit dimensions, and margins use the actual content box. Unity evaluates the anchors on resize; there is no per-frame script or new solver. Ordinary native LayoutGroups continue to lay out descendants.

Mixed fixed/percentage sizes use justify:start. Percentage-only main sizes with zero fixed main-axis gaps/margins can also use center, end and space-between. Totals over 100%, or 100% plus fixed overhead, are diagnosed. Mixed groups can overflow below their required content extent (fixed overhead / remaining fraction); they do not shrink. The parent needs both axes allocated; intrinsic parent size, dynamic membership, pools, wrapping and direct min/max or grow/shrink are intentionally unsupported. Put conditional controls in a stable partition instead. Direct manual visibility changes reserve the original partition; no reflow is promised. Native pooled insertion is disabled for these hosts. The original baked solver remains available for unrestricted dynamic geometry.

NativeAudioRack uses two responsive native nested channel strips with 48% widths and proportional separation. SettingsPanel uses a 30% label and 65% native select in its output row, retaining ordinary flexible-gap layout in the other rows. Shared preview and both runtime integrations use the same anchor placement. Existing element IDs and events are retained when switching modes. Source fixtures cover mixed sizes, padding, margins, row/column axes, validation and sample resizing; Unity and Udon execution remain unqualified.


## Native wrapping: outer footprints and fixed-width heterogeneous rows

AUI's pinned wrap solver (6f560798, LayoutWrap) breaks lines on each child's intrinsic width plus margins and uses the tallest outer item for row height. Horizon's native grid uses a single cell pitch. Native wrapping now accepts differently sized fixed controls with nonnegative margins when their outer footprints match, with existing transparent flow slots preserving the inner control size. Native GridLayoutGroup still owns responsive column count, reflow, measurement and visibility. Uniform cells without margins remain unchanged. Both native builders share one validation and cell-size calculation.

Unequal footprints are supported in fixed-width AND fixed-height ordinary panels with fixed membership. The original AUI row-breaking loop is factored into a shared cursor used for core measurement and placement, and the native editor anchor adapter. Fixed mixed-size children remain ordinary native objects, with their descendants retaining their own layouts. The fixed host cannot flex, wrap inside a repeat/template, or reflow when direct child membership changes; use equal-footprint grid cells for responsive native wrapping. Truly variable-pitch wrapping on changing width remains a baked runtime solver feature, not an approximation using uniform cells.

NativeHud shows inset tiles that retain their individual geometry when resized. The bound NativeLibraryDemo catalogue uses a responsive wrapping filter bar, while the existing scrolling samples retain horizontal scroll coverage. Added compiler and geometry fixtures for both cases. Actual Unity import, runtime rendering and interactions remain unqualified.
