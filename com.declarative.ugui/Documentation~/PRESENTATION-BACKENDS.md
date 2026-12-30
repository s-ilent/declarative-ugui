# Presentation backend qualification and performance comparison

## Design boundaries

`backend="native"|"baked"` remains a layout decision; `presentationBackend` is an importer setting for lifecycle and multi-target state/sequence animation. `NativeLifecycle.Build` produces resolved tracks once at import. The Animator baker consumes the same schedule as the VRCTween and LitMotion adapters. The latter use actual library API calls rather than per-frame script interpolation. Native Selectable transitions are still preferred for simple state feedback. Preview.13 lowers state/sequence motion through the same selected backend. The Animator implementation remains the default; alternative backends read native SpriteSwap state tokens with a single view-wide LateUpdate scan.

The sample's 19 lifecycle alpha targets, 12 entry scale targets and one completion timer mean at most 32 newly created entry handles for the tween paths. Stagger delays playback, not creation: handles are currently created in the same call. They complete and are discarded; there is no steady-state Update callback on either lifecycle driver. The Animator path has one view-level Animator with sampled curves, which may still evaluate while idle. The exact crossover cannot be known from these component counts. VRCTween uses DOTween within SDK; LitMotion uses Burst/job-oriented scheduling plus native binding. Both still incur CanvasGroup/Transform changes and associated uGUI work. Animator uses unscaled time; LitMotion uses the normal scaled-time scheduler and VRCTween SDK timing; compare at timeScale=1. Do not compare backend performance with different animations.

## Reproducible benchmark in Unity 2022.3

1. Import ArrivalGuide from the base package. Duplicate source + stylesheet into separate test directories so changing output/backend does not invalidate existing instances. Select Animator on one, VRCTween in a VRChat project on another, LitMotion in an ordinary Unity project on a third. Keep world scale, camera, resolution, surface recipes, fonts and scene lighting identical. Compile the VRChat program through the inspector.
2. Verify all eleven categories, title, footer and sheet animate in; click Close and confirm exit then no uGUI hits. Reopen by `Enter` or the matching Animator trigger. Disable/re-enable during playback; tween handles should be cancelled and a new enter run. Compare at the same sample times with screen capture; test overlapping close/open calls. Validate different UI scales and Canvas resizing. For VRChat use supported UI raycasting components; test actual build & test, not only the editor proxy.
3. Measure isolated scene runs with 1, 10 and 50 visible views, then 1, 10 and 50 simultaneous entrances/exits. Record idle main-thread CPU, transition CPU peak/p95, allocation per transition, GC spikes, Canvas.BuildBatch / UI rebuild costs, draw calls and GPU frame timing. Also measure staggered *creation* if peak spikes are unacceptable. Use a warm-up and several repeats, and compare only within the same Unity/runtime environment; don't treat editor vs VRChat client numbers as equivalent. Native Animator vs VRCTween must be compared in the same SDK client. Native Animator vs LitMotion in the same non-VRC player. No backend speedup has been measured here.
4. Run the base EditMode lifecycle compiler/clip/sample tests, LitMotion Editor and PlayMode tests, and optional VRChat import test after program preparation. Run real client tests for the Udon heap and playback. Check subasset identity and no generated view sidecars. Record versions and actual logs.

References for native backend APIs:
- VRCTween SDK: https://creators.vrchat.com/worlds/udon/vrctween/ and https://creators.vrchat.com/worlds/udon/vrctween/tween-types/
- LitMotion 2.0.2: https://github.com/annulusgames/LitMotion/tree/v2.0.2 and https://annulusgames.github.io/LitMotion/articles/en/binding.html

## Preview.13 — state motion comparison

Use MotionGuide for a pure state workload and InteractiveGuide for the combined workload. Expected components per MotionGuide: 11 Animators vs one state driver and 11 zero-area state signal Images; InteractiveGuide: 12 Animators vs two drivers (state + lifecycle) and 11 signals. These are expected generated counts, not a runtime measurement. The state driver scans each animated Button and its signal once per frame; it walks only the changed owner's target rows, compares the current property, cancels prior handles and dispatches library interpolation. Frame rows are checked separately; inactive sequences skip sprite writes, active frames use scaled elapsed time. No custom interpolation loop, but scanning/Udon native-call overhead remains. One transparent 1×1 texture and four Sprite state tokens are imported subassets shared per view.

In a graphics-enabled Unity 2022.3 project, reimport each sample using the selected backend. Verify normal/hover/pressed/selected/disabled appearance, repeated rapid hover/release, selection, programmatic Button.interactable and ancestor CanvasGroup gate changes, disabled/re-enabled views, mixed state and lifecycle animation, and base sprite restoration. Verify nested scroll drag remains functional (no EventTrigger). Run adapter import tests including native pointer signals and stable subasset IDs; run LitMotion runtime tests including interrupted tweens and timed sprite advancement. For VRChat prepare both Udon programs, check the backing heap arrays and test actual client UI; the SDK exposure of Image.overrideSprite and Selectable.IsInteractable has not been confirmed by a Udon compiler in this environment. Keep source dimensions and procedural recipes constant. Retain separate sprite sequence fixtures for testing the image path.

Profile idle views, one continuously hovered button, rapid movement between buttons, multiple active image sequences and simultaneous lifecycle transitions separately. Capture main thread, Udon script time, Canvas rebuilds, GPU and allocations; test 1/10/50 views and the same interaction schedule. Compare with Animator in the *same* client/player. The extra signal Image is zero-area/transparent/non-raycast/ignored by layout; it may still incur native UI bookkeeping. Measure whether avoiding idle Animators outweighs this and the state scan. No speedup is asserted.

## Contextual popup placement

The optional VRCTween and LitMotion modal adapters support a trigger-relative popup with one or more external opening buttons. For example:

```xml
<button id="relatedTopics" open-modal="related">Related topics</button>
<modal id="related" modal-presentation="popup" popup-side="right" popup-gap="8"
       enabled="false" dismissable="true" style="width: 210; height: 174">
  <button id="done" close-modal="related">Back</button>
</modal>
```

Choose below, above, left or right. The gap is in view-local layout units (0–128, default 6). Do not specify position, anchor, edges or flex sizing on an anchored popup. The driver measures the trigger's four corners in the view's coordinate system when opening, flips toward the opposite side if there is more room, and clamps the final fixed-size rectangle to the view. Oversized overlays retain authored size. The transparent backdrop intercepts outside clicks; the underlying groups remain gated until closing finishes. Animator still uses explicitly authored popup offsets. LitMotion also hands focus to the first navigable popup control when opening and restores the prior control when closing if another control has not claimed focus. VRCTween does not force selection or capture locomotion inputs.

ContextGuide is an procedural composition based on the shared chrome and related-topic menu of BasicGuide. It includes retained chapter controls, crossfading pages, a tooltip and a contextual overlay. It uses the manual Animator-compatible offset. To test anchoring, first choose LitMotion or VRCTween on the importer, then add `popup-side="right" popup-gap="8"` to the modal and remove `position: absolute; left: 224; top: 142;` from its style. Test with both wide and narrow view dimensions, at normal and scaled/rotated world-canvas transforms. Reopen after resizing or moving the trigger. The checked-in placement and focus tests are regression fixtures, not evidence of a completed Unity or client run.

## Cascading overlays (tween backends)

Multiple native overlays can be siblings at the view root. Opening buttons identify each overlay's parent: buttons outside overlays open a root surface; a button inside another overlay opens its submenu. A fixed root dialog or manually positioned root popup can be shared by multiple buttons; an anchored popup or submenu supports up to eight opening buttons in the same owning branch. Opening the same overlay from different modal branches is rejected. Each submenu uses `modal-presentation="popup"` with `popup-side`. Every overlay in a multi-overlay view starts closed; the compiler rejects cyclic chains. A root overlay may be a manually placed dialog or popup. Animator retains the single manual-overlay path.

Only the active branch is visible. A child takes the parent's input gate while leaving its artwork visible; the child's own full-view transparent shield dismisses only that child. The page remains gated until the root menu closes. Opening a sibling after returning to its parent is supported. The tween drivers stay event-driven; no per-frame stack polling is added. Programmatic ancestor closes while a child owns the gate are ignored. LitMotion returns focus to the opener when focus is still owned by the overlay. VRCTween does not capture the player's movement inputs.

`CascadeGuide.aui.txt` demonstrates three-level contextual navigation: Controls → Input devices → Keyboard, with Navigation as a sibling branch. Duplicate ContextGuide.aui, select LitMotion or VRCTween in its importer, then replace the duplicate's contents with the template. The text extension avoids a failed default Animator import in projects without optional tween packages. It retains shared chrome, chapter crossfades, procedural surfaces and a tooltip. Test the full chain in Unity and VRChat, including outside dismissal, reopening siblings, disabling/re-enabling the view, scaled world canvases and focus behavior. No rendering-cost or parity claims are made without these tests.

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

`CascadeGuide.aui.txt` exercises both options. Select a tween backend before replacing a working .aui with the template.

## Select-driven page groups

For a native page group, `page-select="category"` references a sibling select instead of tabs. Options must have page IDs as values in page order; the initial select index must match the default page. Both tween backends accept select change events, gate input during transitions and retain page content and scroll positions. LitMotion restores focus to the invoking control. VRCTween leaves movement unbound. Animator still uses tabs.

`QuestionGuide.aui.txt` is an independently authored help interface demonstrating category selection, scrollable lists, answer overlays and activation cues. Duplicate BasicGuide.aui, select LitMotion or VRCTween in its importer, then replace the duplicate's contents with the template. The sample currently authors one inactive overlay per question; a shared data-bound surface is a separate general-purpose capability. Unity import, rendering and input behavior require qualification.

The sample art is generated by the two scripts in `Tools~/presentation-art/`. They require Pillow and no external artwork. Use the samples to compare backend behavior, interaction coverage, hierarchy size and measured costs in Unity.

For a reusable fixed root surface, give multiple buttons the same `open-modal` ID. LitMotion wires the invoking GameObject as a persistent event argument when several buttons share a surface, so dismissal restores the actual opener rather than an arbitrary button. No additional runtime component or data-binding language is required. Existing single-trigger and VRCTween event paths remain compatible. This shares presentation only; application code still owns any content changes.

### Shared contextual surfaces

Several buttons can target the same anchored popup. Each opening action supplies the actual trigger rectangle; the shared surface is positioned and clamped relative to that trigger on every opening. LitMotion restores focus to the actual opener, and VRCTween uses bounded, parameterless indexed events (up to eight anchors per surface). No per-trigger copies of the menu, materials or animations are generated. Triggers from distinct modal branches remain invalid. An inactive or disabled opener cannot open the menu. Calls while the surface is moving or already open do not change its anchor. The existing single-anchor and manually placed overlay paths remain supported. This shares a surface and its authored contents; application-specific data binding remains separate.

### Contextual text on shared overlays

For native authoring without an application controller, a button can snapshot existing plain text into a reusable dialog or popup. Supply ordered element IDs with `modal-text-from` and `modal-text-to`:

```xml
<text id="itemName">Studio monitor</text>
<text id="itemDescription">Near-field speaker</text>
<button id="detailsButton" open-modal="details" modal-text-from="itemName itemDescription">Details</button>
<modal id="details" enabled="false" modal-text-to="heading description"
       style="anchor: center; width: 320; height: 200; background: #24364A">
  <text id="heading">Item</text>
  <text id="description" wrap="true">Description</text>
  <button id="closeDetails" close-modal="details">Close</button>
</modal>
```

Sources are existing text elements outside the target overlay; targets are distinct plain text elements inside it. Every opener supplies a complete ordered row. The accepted opening action reads current TMP text immediately before showing the overlay, so application changes to the source text are reflected on the next open. No data is copied on rejected or competing requests, no extra components or polling are required, and text is never interpreted as rich markup. Both tween adapters support this bounded mapping (one to eight fields and one to eight openers); Animator does not. This is a native presentation snapshot, not a replacement for AUI runtime bindings, repeat data or application state. Use the existing runtime's SetText and modal bindings for those cases.

### Overlay entrance and exit effects

Use the existing lifecycle style syntax directly on a modal root, e.g. `enter: fade-scale 220ms out-quad; exit: fade-slide 140ms in-quad;`. Each direction independently accepts fade, fade-scale (94% to/from authored scale), fade-slide (16 view-local units below the settled position), or none. Supported eases are linear, in-quad, out-quad and in-out-quad. Unspecified directions retain the original linear fade and modal-duration. Durations and easing use the existing lifecycle parser. The modal driver owns these effects rather than adding a second view lifecycle controller. Root delays are unsupported. Descendant lifecycle effects and stagger are described under scoped descendant schedules below.

All three presentation backends use the same resolved effect parameters; Animator supports its existing single fixed overlay subset and resolves none in one animation frame. The tween drivers snapshot settled geometry after placement, cancel handles and restore the authored pose on completion or disable; the backdrop and input gate persist through exit. A slide may temporarily extend beyond the clamped final popup rectangle. No layout offsets accumulate on reopening. The shared-details example demonstrates distinct entry and exit effects.

## Scoped focus and navigation (LitMotion)

The ordinary Unity tween adapter confines directional navigation to the active dialog or submenu. It resolves candidates at the time of a move in dialog-local coordinates, skips inactive/disabled controls, wraps at edges, and brings a newly selected control into its ScrollRect viewport. Native slider and scrollbar value adjustment keeps its own axis; editing text and expanded dropdown lists retain native control handling. Cancel is sent through Unity's existing EventSystem (keyboard or controller binding), closes only a stable dismissable top overlay, and never closes a parent while a child is active. A dismissable overlay without selectable controls can receive cancel at its surface. No global key polling or input module is added.

An optional `initial-focus="controlId"` on a modal or page identifies a descendant native control (button, toggle, slider, input, select or tab). If it becomes unavailable, focus falls back to an eligible control. Page switches remember the most recent page selection, prefer it on return, then use initial-focus or the first eligible control. A selected dropdown remains selected; a now-disabled active tab moves focus into the destination page. Programmatic changes do not steal unrelated selection. A start-open overlay does not claim focus from other views on load; use normal EventSystem selection or open it explicitly. Dismissal restores the invoking control or an eligible fallback in the same view/parent branch. These focus hints require LitMotion; Animator and VRCTween retain their previous pointer/native navigation behavior and reject explicit hints instead of silently ignoring them. VRChat locomotion is never rebound. Dynamic nested dropdown items retain their original navigation rather than receiving scoped relays.

Both tween modal drivers preserve live underlying CanvasGroup flags on every accepted open (including single overlays). Closing restores the captured values rather than overwriting application changes with import-time defaults. A start-open surface uses its serialized pre-gate values. Changes to the owned gate itself while the overlay is open are not supported.

Try `FocusGuide.aui.txt` by duplicating an existing .aui asset, selecting LitMotion and replacing the contents. It combines tab focus memory, two openers sharing one surface, a spatial button row, native slider adjustment, scroll reveal, focus styling, and Cancel-to-dismiss. Test using the project's normal EventSystem and input module; the sample does not install one or create an input asset.

Both tween drivers also expose a parameterless `Dismiss` method for explicitly wired Cancel/Back events. It honors dismissable, transition and parent-gate checks; `Close` remains the explicit confirmation/close action. VRCTween does not register an input handler or bind a key.

### Responsive and constrained overlays

For tween presentation, `modal-fit="viewport"` treats the fixed authored width and height as preferred maximum dimensions. Centered dialogs and anchored popups shrink independently to the view's available width and height, without scaling their contents, then recover the preferred dimensions when space returns. `modal-margin="12"` reserves an inset in view-local units (0–128; default 0). Anchored popups can also use the margin without fitting. With very small view dimensions the effective margin is reduced to leave a positive viewport. Fixed manual-offset popups retain their existing geometry.

For an anchored popup, `popup-align="start|center|end"` controls the cross-axis alignment (left/right for vertical placement, top/bottom for horizontal placement); `popup-flip="false"` disables opposite-side fallback but retains clamping. Defaults preserve previous placement. `modal-dim="0.3"` changes scrim opacity independently of placement and dismissal (0–1; default 0 for popups, 0.6 for dialogs). A transparent scrim still intercepts input.

Use normal native layout inside a fitted modal: give the main body a `scroll` with `grow: 1; min-height: 0` and keep header/footer outside it. Fitting does not automatically invent a scroll hierarchy or guarantee that fixed headers and footers fit extremely small views. `RefreshPlacement` remeasures the active anchor and view after a layout change; LitMotion additionally responds to view dimension changes while stable. VRCTween exposes the same explicit event and refreshes on open and completion, without polling. For cascades moved programmatically, refresh the parent first. During motion the settled pose is restored before a final refresh. Resize qualification requires a real Unity Canvas.

The existing modal motion syntax additionally accepts `fade-scale-slide`, combining scale and translation on the same eased clock with the fade. Animator supports the combined effect and dim controls for its existing fixed single-overlay subset, not responsive fitting. The SharedDetails and FocusGuide examples show fitted dialogs, a growable scrolling body and composed motion.

### Composed page transitions

Individual `page` roots can now use the same lifecycle syntax as modal roots: `enter: fade-scale-slide 220ms out-quad; exit: fade 140ms in-quad`. Each direction can select fade, fade-scale, fade-slide or fade-scale-slide, with positive lifecycle durations and quadratic or linear easing. The page-group scheduler owns these effects; it does not add a view lifecycle controller. Slide motion requires `clip="true"` on the pages viewport. State transitions and lifecycle effects must not also write the page root's opacity or scale.

Without explicit styles, existing `page-duration` timing is unchanged: crossfade runs both directions over that duration, sequential runs two half-duration fades. With styles, crossfade lasts the maximum of outgoing exit and incoming enter durations; sequential lasts their sum. The incoming page waits for exit in sequential mode. The input gates remain closed for the whole pair; after completion, both pages have their settled transforms restored and only the destination remains active. The tween adapters cancel and restore transforms when disabled. Fixed Animator page groups use generated pair clips with the same timing. PageGuide and FocusGuide demonstrate the composed effects. Explicit `none` and delays on page roots are not supported; descendants have their own scoped schedules described below.

### Scoped descendant schedules

The nearest modal or page root now owns its descendant lifecycle tracks. The existing `enter`, `exit`, `enter-delay`, `exit-delay` and direct-child `stagger` grammar works unchanged inside those surfaces. Descendant effects remain fade or fade-scale; slide/combined effects are available on the surface roots. Put `stagger: .045` on a modal or page (or an ordinary descendant container), and author motion only on the children that should participate. A sibling without a track does not consume a stagger slot. The view lifecycle never takes ownership of these descendant tracks. Each scope is bounded to 256 tracks and 60 seconds per direction, excluding the surface's own effect.

Entry of the root and descendants is concurrent, with the input gate held until the longest entry completes. On exit, descendants play first, then the root exits, including the backdrop for modals. This avoids a root fade hiding a delayed child exit. A sequential page switch waits for the complete outgoing child and root exit before the incoming root and children enter; a crossfade starts the incoming schedule immediately and holds input until both sides complete. A start-open modal or initial page begins in its stable authored state, not an automatic reveal. Changing selection, text, or geometry does not restart the schedule.

The tween adapters use the existing lifecycle driver in scoped mode only where child tracks exist. The owner starts it explicitly, owns the single completion timer and gate, then resets descendant alpha and scale before settling or deactivating either surface. Scoped drivers do not schedule their own completion timer or manipulate root input state. Animator binds the same descendant channels into the existing modal/page pair clips, with authored stable poses. No additional per-frame controller is required. Scope roots still cannot use root delays or view exit buttons; controls inside a page-group host but outside a page cannot use an independent lifecycle schedule. Nested page groups are described below.

SharedDetails demonstrates staggered dialog content; FocusGuide demonstrates page-local reveals while preserving focus restoration. Both can be exercised repeatedly, including dismissal during view disable. Import and runtime fixtures check scoped ownership, serialized target tables, delay calculations, and restoration. Unity and UdonSharp execution are required to qualify the adapters.

### Procedural guide chrome

The layered presentation guide uses native SDF panels for its view background, sheet, header, section bars, decorative rings and category tiles. The numbered tiles use native text and simple rounded panels, not baked illustrations. Normal/hover/pressed/selected/disabled tinting and multi-target state motion remain authored in AUI; gradients and borders share the existing immutable material recipes. Guide.auis is the shared skin for the basic, contextual, cascade and question examples. ArrivalGuide retains its lightweight native Selectable transitions; MotionGuide and InteractiveGuide retain explicit state ownership and per-backend animation. Sprite swaps and sprite sequences remain supported and covered by independent regression fixtures, not required for the presentation guide's appearance. TMP inline sprites in RichGuide are an intentional typography demonstration, not baked chrome. No new textures, material workflow or shaders are needed.

`PresentationShowcase.aui.txt` is the consolidated tween-backend sample. Duplicate a simple .aui, select LitMotion or VRCTween, then replace its contents with the template, keeping the view in a first-level sample folder beside 03 Resources. It combines procedural control parts, retained pages with staggered motion, a responsive shared-context modal, a trigger-relative submenu and delayed tooltips. Controls are intentionally local demonstrations, not an audio engine. The showcase has no raster image dependency. The older original PNGs remain under `03 Resources/Sprite Fixtures` as independent sprite test assets/compatibility inputs; the guide templates do not reference them.

### Start here: the presentation sample

Open `00 Start Here/PresentationShowcase.aui` in the Layered presentation guide sample. It imports directly with the default Animator backend and no optional SDK: Library, Mixer and Help, retained native controls, procedural surfaces, page/descendant motion, one shared fixed information dialog, and a tooltip. Drag the imported GameObject into the scene and use the normal project EventSystem. The .aui files in `01 Feature Guides` are focused feature demonstrations, not prerequisites or separate stages of the showcase.

`PresentationShowcase.aui.txt` is the advanced variant for LitMotion or VRCTween. Duplicate the .aui showcase, select the optional backend on that duplicate, replace its contents with the text template from `02 Advanced Templates`, then reimport. Keep the duplicate in a first-level folder beside `03 Resources`. The advanced variant adds responsive/contextual dialog placement, cascading menus and delayed viewport-constrained tooltips. The template is deliberately not an automatically imported .aui because those features require a tween adapter. `FocusGuide.aui.txt` specifically requires LitMotion. Other text templates document their own optional backend requirements.

If the sample has previously been imported under Assets/Samples, update the package first. Back up custom edits, remove the old copied sample folder and reimport through Package Manager. Do not merge the flat and organized copies because the moved assets retain their Unity GUIDs. Updating package code alone does not update existing Assets/Samples copies.

### Nested page navigation

Put each nested tabs/pages pair in its own panel or div **inside a page** of the enclosing group. Use explicit, distinct `for` and `id` references at every level. Each viewport has its own layout, navigation, motion timings and input gate. The outer lifecycle plan does not animate the inner page tracks; the nested scheduler owns them. An enclosing page gate blocks its descendants during entry/exit; tween adapters also reject direct navigation requests until all enclosing pages are stable and active. Nested groups outside an enclosing page are diagnosed instead of silently sharing a navigation hierarchy.

Changing the outer page preserves native controls and the nested selection. LitMotion and VRCTween settle an interrupted nested transition to its destination when its host is disabled; Animator retains its controller state while inactive and resumes an unfinished clip when reactivated. LitMotion remembers eligible focus through all enclosing page scopes, falling back to an eligible current control when the old selection is no longer available. Native focus hints and forced selection remain LitMotion-only. Animator still requires tabs; dropdown-driven navigation requires a tween adapter.

Try `01 Feature Guides/NestedNavigation.aui` with the default Animator or either installed tween adapter. Select Display inside Settings, change High contrast, switch to Overview, then revisit Settings. Check the selected inner tab and the toggle value. Also leave Settings while its inner transition is running. Test each backend in the project EventSystem; no new runtime controller, polling or generated prefab sidecar is required. Actual Unity and Udon execution is still required for qualification.

### Master-detail navigation and page links

A native pages group may name a sibling panel/div with `page-nav="menuId"` instead of a tabs strip or page-select. That panel can contain grouped headings, nested layout containers, scroll content and composite native buttons. Each page needs exactly one primary button with `page-link="pageId"` inside the menu. The active button uses its selected style (falling back to disabled style); its interactability is owned by the same page driver as a tab. Primary buttons use native Selectable feedback. Additional page-local buttons may use `page-link` to navigate to another page of the same group, including when using ordinary tabs or page-select. Those links remain ordinary buttons: they do not become selected menu entries. All requests use the existing page schedule, and ancestor/page/menu gates block normal input during a transition. A link cannot target an unrelated or nested group, carry another presentation action or be authored disabled. The original runtime profile rejects these editor-only attributes.

`01 Feature Guides/MasterDetailGuide.aui` demonstrates grouped master-detail navigation, composite selected menu items, page-local next/back links, scoped content motion and retained native settings. It imports with Animator or either installed tween adapter; no new runtime component or polling is required. The original eight-page limit and backend-specific selector/focus constraints still apply. This is local selection, not a dynamic data-bound list. Optional history is described below.

### Local navigation history

Opt in per pages group with `page-history="16"` (2–64 visits, including the current page). Native buttons in that group's host may use `page-back="groupId"` or `page-forward="groupId"`, naming the pages group rather than a destination page. These buttons can sit in a separate toolbar, a page-nav menu or the group's own pages. The compiler rejects foreign/nested-group buttons, competing actions and invalid capacities. History requires LitMotion or VRCTween; the Animator backend rejects it at import rather than approximating a stateful stack with static clips.

The default page is the first visit. Accepted tab, select and page-link requests append visits; same-page, gated and invalid requests do not change history. Back and Forward move the cursor without appending. A new visit after Back discards the forward branch; reaching capacity evicts the oldest visit. Buttons are disabled at the ends and throughout transitions, then updated when the existing page schedule settles. Histories and retained controls survive ancestor page disable/re-enable for the lifetime of the view instance; interrupted accepted transitions settle to their destination. Each nested group retains its own history rather than sharing or implicitly traversing the outer group's history. There is no persistence across scene reloads and no network synchronization. The fixed integer buffer is allocated only for opted-in groups; no extra components or polling.

Try `02 Advanced Templates/NavigationHistory.aui.txt` using the same optional-backend template workflow as the other advanced examples. Switch the outer tabs and use station Back/Forward; switch the inner tabs, leave Settings and return using outer Back. The inner history remains independent. After inner Back, choose a different destination to discard its forward history. Unity and UdonSharp qualification remain necessary.

### Disclosure and accordions

Use a native toggle with `disclosure="bodyId"`, immediately followed by its sibling panel/div in a vertical section with `align: stretch; justify: start`. The toggle's checked value controls initial expansion. The body uses ordinary fixed or intrinsic height, with no grow, shrink, external margins or percentage-flow slot. Inactive bodies retain native control values and nested expansion state; Unity layout excludes them from preferred size. This works in scroll content. The toggle can use the existing procedural box and mark styles.

For an accordion, give each section toggle `disclosure-group="groupId"` naming the panel/div that directly contains its section panels. At most one section starts checked. The native ToggleGroup allows every section to close, and opening a new one closes the previous one. Nest independent sections inside bodies to build expandable navigation trees. No selection or application-data model is added.

The default Animator profile uses instant native Toggle events. Set `disclosure-duration=".18"` (0.016–2 seconds) on a toggle and select LitMotion or VRCTween for animated height. At each opening, the adapter rebuilds the section at its allocated width, measures the body's live native preferred height, clips the body and animates the existing LayoutElement height. Descendants are non-interactable during the transition. An interrupted toggle reverses from the current animated height; hiding the enclosing section settles its accepted state. Once settled, original layout constraints are restored so later text or content changes reflow naturally. Sibling layout gaps appear/disappear with body activation; they are not independently animated. The tween runs only during the transition; the VRCTween path uses the SDK virtual float tween callback to write layout properties. Concurrent nested resizing can change the final preferred height; the open state always returns to live layout rather than retaining a cached height. Animated disclosure is not supported by Animator or the original dynamic AUI runtime.

Try `01 Feature Guides/DisclosureGuide.aui` for the default profile, or `02 Advanced Templates/DisclosureGuide.aui.txt` with a tween backend. Check nested state, exclusive accordion switching, repeated reversals, scroll extent and wrapping at narrow widths. Test with actual Unity layout and VRChat ClientSim before relying on the animated backend. Direct scene regeneration does not generate presentation wiring; use the imported view.

### Non-modal notices

A panel/div with `notice="true"` is hidden initially. Native buttons use `show-notice="panelId"` or `hide-notice="panelId"`. Put the target in a vertical start-aligned flow stack without layout slots; multiple authored targets stack independently in source order. Do not nest presentation scopes inside the notice. Triggers belong to the same page/modal scope. Instant manual notices use native SetActive events with no extra runtime driver. For timed and fading notices select a tween adapter: `notice-timeout` is 0 or 0.016–120 seconds, `notice-duration` is 0 or 0.016–2 seconds. Dwell begins after fade-in; refresh replaces the previous timer, reversal starts from the current alpha, and fading notices close their own input gate only. Disabling the owning hierarchy cancels timers and hides timed/fading notices; instant manual notices retain their activeSelf state. No global blocker, queue, dynamic allocation, polling or application actions are added. Reusable non-modal confirmation panels expose ordinary native buttons; data-driven text/actions and modal confirmation integration remain separate. The timed driver is local to each authored notice. See NoticeGuide for the native and optional-backend variants.
