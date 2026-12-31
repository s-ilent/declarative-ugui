# AUI runtime qualification gallery

The original AUI gallery is retained, including its original handwritten logic and `RunTests` self-test. `NativeRuntimeDemo.aui` is a small qualification view adapted from the original Controls and Lists examples: the same generated AUI bindings, signals and state system drive ordinary Unity layout groups.

## Prepare the actual imported prefabs

1. Install both Declarative uGUI packages in a Unity 2022.3 VRChat Worlds project. Import TMP Essential Resources. In Package Manager, import **Demo** from the optional runtime package. Keep only one version of the gallery sample in the project (view class names must be unique).
2. If your project already has an AuiSettings asset, ensure its `langFolder` contains the gallery's language JSON keys. In a dedicated test project, set it to the imported Demo's `lang` folder. If there is no settings asset, the workspace discovers the sample's `lang` folder automatically. Do not overwrite a project's translations. For full Japanese/Turkish coverage use appropriate TMP fallback fonts or the original AUI font baking workflow with your font sources.
3. Allow Unity to finish preparation and script compilation. The sample's handwritten `.cs.txt` files are the original upstream C# sources (not compiled until the matching generated partials exist); preparation copies them to the author's `.cs` files without overwriting existing logic. The generated `.g.cs` and Udon program assets are required source/compilation inputs, not prefab sidecars. The sample's `.aui.meta` files already select runtime mode and the correct output type. If automatic preparation is disabled, use **AUI → Rebuild All Views**.
4. Check the Inspector diagnostics on `AuiGallery.aui`, `AttachDemo.aui`, and `NativeRuntimeDemo.aui`. They should have a GameObject as the main imported object. Select them and run **AUI → Validate Selected Runtime Prefabs**. This checks serialized element tables, compiled Udon programs, nested parent routes and persistent button/slider event targets. It does not execute Udon.
5. Drag the three `.aui` assets into a VRChat test scene. Do not drag the child gallery pages separately: they are Component output. Add the original services using **AUI → Rebuild Language Table** and **AUI → Rebuild Input Panel**. The input and language services are scene objects, never importer settings. Check that the language table includes gallery keys. For editor Play Mode, use the project's ClientSim setup; for final qualification use a VRChat Build & Test.

## Baked solver / original runtime gallery

| Page | Actual behavior to exercise |
|---|---|
| Overview | Nested pages, typed navigation event, bound progress bar |
| Texts | Bound strings, escaping, placeholders and wrapping |
| Controls | Slider dragging, toggle and conditional banner, dropdown/options, keyboard input, disabled button, hover/press |
| Lists | Add/remove/sort, row selection, repeated row toggles and empty state |
| Layout | Bound layout properties, re-solve, class changes, absolute positioning |
| Styles | Hover/press/selected/disabled states; transitions, easing, class and style bindings |
| Theme | Shared variables and dynamic theme changes |
| Runtime | Create, move, destroy templates, pooled text, nested PlayerCard, modal |
| Language | Picker and language changes |
| Log | Routed child events, pass/fail results |

Press the **Run tests** button in the gallery. The upstream `AuiGallery.RunTests` method drives its children's typed APIs and checks bound text, controls, list visibility, layout changes, class binding, variable changes, template creation/destruction, page selection and localization. Inspect the in-world PASS/FAIL summary and `[AUI gallery]` Console lines. This is not a substitute for clicking the actual controls; manually test the controls above, especially pointer routing and animations. The upstream runtime disables tweens when its VRChat availability probe fails, so motion must be qualified in a client with tweens available. `AttachDemo` requires actual local-player tracking to qualify.

## Native layout / original runtime

`NativeRuntimeDemo.aui` uses `backend="native"`. Drag it in, then:

- Drag Volume; verify the slider's label and status update.
- Toggle Mute; verify the banner appears/reflows and Ping becomes disabled; toggle again and click Ping.
- Add/Remove rows until full/empty; verify live rows reflow and empty text appears.
- Hover and press the buttons; verify the original state styles (and animations when available).
- Resize the child Canvas RectTransform horizontally; verify the fixed-width slider stays fixed and the growing text region absorbs the difference. Do not resize by scaling the Transform.

To compare the original solver, temporarily change only `backend="native"` to `backend="baked"` in this fixture, let the same code and `.aui` reimport, and exercise the same interactions. Restore the native setting afterwards. The full gallery deliberately uses the original solver. Arbitrary state-dependent layout and advanced parked controls still require it. Native selects reuse the original popup, reserved rows, typed bindings and scrim; popup positioning reads the actual native header RectTransform. Authored capacity must fit the view; oversized scrolling option lists remain out of scope. In NativeNavigationDemo, open Output profile, select a runtime-filled option, resize the canvas and repeat. Open native popups follow layout until closed; if the header is hidden or the well no longer fits, the popup closes. EditMode coverage probes the actual imported popup geometry; client interaction and Udon compilation remain unverified. 

The additional `NativeNavigationDemo.aui` exercises the existing runtime's page tables, tab signals, modal stack and a fixed-size nested PlayerCard component with a typed child event. Prepare it together with the gallery. Click Summary/Members repeatedly (including during crossfades); check the selected tab, child event status, and unchanged header. Open the confirmation, dismiss via Cancel/backdrop, reopen and Accept; check that the underlying controls do not respond through the scrim. Resize the Canvas and repeat. The pages share a stretched content box; the centered 300×160 modal and 210×40 nested view remain fixed-size. Use the baked solver for general modal placement and responsive nested solver resizing. EditMode tests inspect the actual hierarchy, original serialized tables, and resize geometry with both pages and modal active; they do not execute Udon state transitions.

## Tests

Enable both packages in the Unity Test Framework (`testables` in the project manifest). Run `AuiGalleryImportTests` after the sample is prepared. It checks actual imported assets, real layout reflow, a pixel render in the graphics-enabled built-in pipeline, and local fileID identity for unchanged native runtime controls across reimport. Run the retained upstream layout/modal/attach tests and base `RegenerationTests` as well. The new tests have not been executed by the package author in Unity. The native sample, gallery runtime interactions, Udon heap serialization and override preservation during runtime markup insertions remain unqualified until run in Unity/VRChat.

## Native parked templates and pools

`NativePoolDemo.aui` uses AUI's existing templates, tag pools and slots. Queue creates one of three prebuilt track panels, Note inserts a pooled text at the beginning, Move reparents the last entry between the scrolling Pending list and the Completed column, Remove parks it, and Deal card takes a prebuilt PlayerCard from the slot. Fill each pool, remove an item, and create again to check identity reuse. No runtime object creation is involved.

Native destinations are authored non-wrapping flow containers (including the actual ScrollRect content). The runtime uses the original logical element tree and derives the movable root's flexible axes from the destination. Pages hosts, grids, leaves and dynamically created containers are not destinations. Native geometry is authored at import; runtime class changes can alter visual styling but not arbitrary layout geometry. Advanced controls within parked templates remain on the baked solver. Slot views use their declared component size.

The EditMode regression invokes the real C# proxy creation/move/destroy operations on the imported hierarchy, with scene-service startup and Udon scheduling explicitly bypassed. Udon compilation, ClientSim interaction, child startup, and rendering remain unverified until executed in Unity/VRChat.

## Large catalogues using repeat pagination

`NativeLibraryDemo.aui` shows a synthetic 1,003-record album catalogue using six prebuilt repeat rows. Next/Previous navigate pages; the shortlist reduces the data to eight items and Empty exercises the existing repeat empty state. Select an album and navigate away/back to see that selection follows the data ID, not the physical row.

Use `RepeatIndexForElement(E_ALBUMS)` to identify an existing repeat, then `SetRepeatPage(repeat, total, requestedPage)` to clamp the page, show the correct number of existing rows and obtain the first data index. Fill visible rows with the existing generated item setters. A click still supplies a local row; `RepeatDataIndex(repeat, row)` resolves it to the current data index. `GetRepeatPage` and `GetRepeatPageCount` support the existing bound page indicator and disabled buttons. `SetRepeatCount` restores ordinary unpaged behavior. Both solver and native repeats share these operations, and parked templates are not pageable repeats.

This follows the pinned HorizonDataGrid fixed-slot pagination model (Horizon-GUI/Runtime/Core/HorizonDataGrid.cs), adapted to the original AUI repeat table and signals rather than porting Horizon's separate data store, SmartSlot or callback dispatcher. Data, record identity and selection state belong to the controller. This is explicit pagination, not automatic scroll virtualization or a claim of measured frame-time improvement. The geometry and object count depend on page capacity, not total data count.

EditMode tests exercise actual imported proxy methods, including the last partial page, shrinking the data, the empty state, integer limits, return to an ordinary repeat and unchanged GameObject identities. Unity/Udon compilation, real client interactions and Canvas performance measurements still require execution in Unity.

## Continuous fixed-height virtual lists

`NativeVirtualListDemo.aui` uses ten existing AUI repeat slots to browse a synthetic 10,003-track catalogue. Drag/scroll the native list, use First/Last to jump, select a track, and scroll away/back. Shortlist and Empty exercise data replacement.

`<repeat virtual="true" max="10">` must be the sole child of a native scroll with a fixed authored viewport height. The repeat uses vertical start/stretch flow, zero padding and fixed-height stretch-width panel rows; max covers the viewport plus two overscan rows. Set `SetVirtualRepeatCount(repeat, total)` from the controller, then override `OnVirtualRepeatWindowChanged(repeat, first, count)` to fill existing item setters. The original row-local `onselect` maps through `RepeatDataIndex`. `ScrollVirtualRepeatTo` jumps to a data index. Ordinary repeat counts or pages disable virtualization and clear its spacers.

Two non-interactive layout spacers represent all off-window records, retaining the full scrollbar range with no object per record. ScrollRect's existing event drives window changes; no Update polling or runtime object instantiation. Rebinding is bounded by the authored pool, not total data size. The current implementation rebinds all visible slots when the window moves, not just newly entered rows. It supports display rows and row selection, not variable heights, embedded editable controls, or a viewport enlarged beyond its authored capacity. Counts exceeding a conservative 1,000,000-unit physical extent are rejected (rather than degrading floating-point scroll precision).

The imported-prefab regression probes actual C# window and spacer operations on the proxy with controller callbacks bypassed, checks total extent, tail position, short/empty data, return to pagination, and stable row identities. The serialized heap audit checks the ScrollRect's existing view event target. Actual Unity rendering, drag/click behavior, Udon compilation and performance measurements are not yet executed.

## Bound atmosphere controls and iteration measurements

`AtmosphereControlsDemo.aui` is a self-contained representative atmosphere control panel with typed slider and select bindings, tabbed pages, fractional TMP font sizes, and repeated option labels in distinct selects. It does not depend on a sky renderer. Prepare it once, then choose **AUI → Benchmark atmosphere control iteration**. The benchmark copies it into a unique scratch folder under Assets and runs cold preparation, a literal text/colour edit, a gap/layout edit, and a new binding. It persists its phase across script reloads. The Console reports wall time, analysis, whether generated source was written, AUI-requested Udon compilation time (or skipped), and import time. SDK automatic compilation can also run outside AUI; wall time includes waits but the Udon timing covers AUI's explicit CompileSync only. Scratch assets remain for inspection. The original sample is unchanged.

Before this change, queued preparation unconditionally invoked CompileSync even for a current program. Visual edits should now leave generated source and program signatures equal; a new binding requires a new controller signature. Regression tests probe the imported sample and source hash invariants, scene overrides, scoped option names, and actual visible TMP characters/pixels at three Canvas scales. These tests and benchmark have not been run in Unity in the source-editing environment.

Normal pending preparation is DUI304; DUI303 in the status panel is a failed or stale Udon program after preparation. One manual request resumes even with Auto Prepare off. Failure stops automatic retries for that imported revision; correct errors and retry explicitly. The preview button uses the original AUI uGUI preview builder without generating controller/program assets. Existing runtime World Canvas hierarchies preserve legacy Canvas child names; new samples explicitly name the child. Changing the optional Canvas child name may change local fileIDs; do not rename existing imported children if overrides depend on their names. Component retains enum value 1 and has no standalone Canvas; World Canvas retains value 0.

Implicit option hierarchy names are based on value, translation key or literal label within the parent select; duplicate inferred identities require explicit IDs. Reserved rows have separate identities, and explicit IDs retain their names. The original binding remains an integer index; reordering authored choices does not translate an old index into a new index automatically. Visual-only reimports preserve option order and default/controller selection.


## Responsive component composition

Prepare NativeAudioRack.aui together with NativeChannelStrip.aui (the latter is Component output). The rack contains two uses of the same native child, each with independent gain/mute state, live meter, and typed child events. Reset mix writes the parent bindings back into the children. This is a UI mixer example, not audio processing.

Open the rack in AUI Preview and change Width from 720 to 480, then back. The two columns should shrink toward their authored minimum widths; the auto-width sliders and meters should track each component's content box. The preview fields do not edit the source or prepare controllers. In a scene resize the actual Canvas RectTransform, exercise both sliders and mute toggles, then reset. Edit only a child layout declaration and confirm the child's imported asset and the parent's copied component update without changing either generated controller source. The earlier PlayerCard remains fixed-size because it uses the baked solver. These steps require Unity; they have not been executed here.

### Shared catalogue details dialog

In `NativeLibraryDemo.aui`, rename an album, then use its **Details** button. The controller receives the current repeat row, resolves the stable data index, populates the three typed detail bindings and then the declarative modal action opens one shared dialog. Close it with Return to catalogue or the scrim, go to another catalogue page, and inspect a different album. Verify that the displayed title, catalogue ID and entry number match the new row; the bound `DetailsVisible` property must return to false after dismissal. This is a local sample with generated catalogue entries and procedural cover art; no audio playback is implied. Check actual Play Mode/client behavior before qualifying this fixture.


## Signal listening desk — integrated multimedia sample

Prepare and drag `SignalDeskDemo.aui` into a scene. This is an original local music interface with procedural cover artwork, reusable cover components, three workspace pages, back/forward history, stable repeat-row context, cascading menus, a saved-track filter, animated track disclosure, timed notices, shared transport, and a runtime reduced-motion preference. It needs no network or third-party media.

The default layout is 780 × 580. For a compact listening session, resize the view to approximately 520 × 500: the cover/description and persistent transport change from rows to stacked groups, while each workspace page scrolls independently. The sidebar and playback controls stay available. Resize back to the default width and check that playback, gain, selected page and the same control objects are preserved. These are intended qualification sizes, not a measured minimum viewport guarantee; verify TMP and scrollbar geometry in Unity.

For audible playback, add an AudioSource to the imported instance (or assign a local AudioSource), disable Play On Awake and Loop, and assign it to **Audio Output** on the generated controller. Assign the three included PCM WAV clips from `SignalDeskAudio` to **Audio Tracks** in this exact order: FirstLight, HarbourLines, Afterimage. The importer itself creates no scene references. Without assigned clips, the app clearly labels its mode as a silent preview and runs the same transport timeline. The three short audio sketches are original synthesized test assets released under CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/); the AUI/controller code is MPL-2.0.

Exercise Discover → Library → Now playing → Back/Forward; play, pause, seek, change track and change gain/mute. Move either volume slider and confirm the player and persistent transport stay synchronized. In Library, open More on each row, open More options, save/remove a favorite and filter Favorites; check the anchor, branch dismissal, typed status and notice expiry. On Now playing, expand/collapse track information and reverse during animation. Toggle Reduce motion and repeat. Resize the native Canvas and check that the sidebar, artwork, text and transport reflow without changing source. All state is local to the view instance; it is not a shared world media player or persistent playlist service.

Unity Play Mode/client rendering and interaction still need qualification; the sample has not been executed in Unity here.
