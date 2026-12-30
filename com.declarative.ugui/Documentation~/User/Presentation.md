# Presentation and procedural graphics

Import **Layered presentation guide** from Package Manager. Open **00 Start Here/PresentationShowcase.aui** in a scene with your normal EventSystem and enter Play Mode. Try the tabs, styled controls and dialogs. Open an example in **01 Feature Guides** to try a particular feature separately.

## Procedural surfaces

Describe panels in a stylesheet instead of exporting an image for every size. A procedural UI shader draws rounded corners, gradients, multiple borders, shadows and bevels.

```css
.card {
  padding: 12;
  gap: 8;
  background: linear-gradient(180deg, #42627E, #2A435B);
  border-radius: 8;
  border: #718FA8;
  border-width: 1;
  box-shadow: 0 4 8 #0008;
}
```

Apply the class to a panel:

```xml
<panel id="card" class="card">
  <text id="cardTitle">Audio settings</text>
</panel>
```

Set `border-radius` to one value or four corner values. Choose `corner-curve: circular`, `parabolic`, or `cubic`. Add a second border band with `border2-color`/ `border2-width`, or inset and outer shadows with `box-shadow`. The AUI syntax takes a colour for `border`; set `border-width` separately rather than using the full CSS shorthand. Gradients accept two to four ordered stops.

Native control parts have their own styling properties. For example:

```css
.level {
  height: 32;
  background: #192734;
  border-radius: 4;
  fill-background: #5DBCB0;
  fill-border-radius: 3;
  thumb-background: #E8F5FA;
  thumb-border-radius: 9;
}
```

Use `class="level"` on a native slider. The showcase also uses separate styles for progress fills, toggle boxes and marks, select popups and options, and other control parts. See the [full procedural style details](../PROCEDURAL-STYLE.md) for supported property values and backend limitations.

Identical decoration recipes can share materials, but different masks, texture atlases, shadows and draw order can split Unity batches. Measure performance rather than assuming a particular draw-call count. Rounded corners do not change the rectangular clipping and input regions of uGUI.

## Interactive states and animations

For simple buttons use style state selectors:

```css
.action { background: #36546F; border-radius: 6; transition: background .12s linear; }
.action:hover { background: #4E7899; }
.action:pressed { background: #2A435B; }
.action:disabled { background: #596879; }
```

To animate the appearance of a native imported view's composite buttons, use `animate="true"` and `state-owner="button"` on decorative descendants. Open the MotionGuide sample for a complete example. Entry, exit, and stagger styles describe view or page transitions without hand-authoring animation clips.

The base importer defaults to Unity Animator. When **AUI Runtime** is off, choose **Presentation backend** in the Inspector:

| Backend | Best starting point |
| --- | --- |
| Animator | Built-in Unity, no optional packages; first sample to try. |
| VRCTween | VRChat world with the VRChat integration; prepare its runtime program if prompted. |
| LitMotion | Ordinary Unity with the [LitMotion adapter](../../../com.declarative.ugui.litmotion/README.md). |

The original AUI runtime uses its own state/transition mechanisms when enabled. The optional presentation drivers are for native imported views with AUI Runtime off. Feature support varies, especially for advanced overlays and focus management.

## Pages, dialogs and tooltips

`tabs` can control a named `pages` group. For example:

```xml
<panel id="pageHost" style="grow: 1; gap: 8; align: stretch">
  <tabs id="navigation" for="sections" style="height: 38; flex-direction: row; gap: 8">
    <tab id="libraryTab" page="library" style="grow: 1">Library</tab>
    <tab id="settingsTab" page="settings" style="grow: 1">Settings</tab>
  </tabs>
  <pages id="sections" default="library" mode="crossfade" style="grow: 1">
    <page id="library"><text id="libraryText">Your library</text></page>
    <page id="settings"><text id="settingsText">Your settings</text></page>
  </pages>
</panel>
```

The sample provides styled active tabs, a shared modal dialog, a contextual tooltip and page transitions. Use individual guides for nested navigation, shared overlays and contextual menus, and the optional tween templates for advanced focus or navigation history. Tooltips have rules for their target, position and delay. Check the runtime sample for your target control and backend, as the syntax and support vary.

### Presentation actions with typed application state

With **AUI Runtime** enabled (Managed or VRChat), ordinary buttons can now use `page-link`, `open-modal` and `close-modal` to address existing runtime pages and dialogs. No additional Animator or presentation driver is required.

```xml
<button id="libraryLink" page-link="library">Browse library</button>
<button id="inspect" open-modal="details" onclick="PrepareDetails">Track details</button>
<modal id="details" enabled="{detailsVisible}"
       style="width: 360; height: 180; anchor: center">
  <text id="selectedTitle" text="{trackTitle}"/>
  <button id="dismissDetails" close-modal="details">Close</button>
</modal>
```

Declare the target page inside an ordinary runtime `pages` group. Its tabs can retain their integer binding. An action may also appear inside a repeat row, with the normal typed `onclick` row handler. For example, a controller's `PrepareDetails()` or `PrepareDetails(int row)` sets `TrackTitle` before the dialog opens. When both attributes appear on a button, the handler runs first, then the action; the modal's `onopen` or page group's `onchange` follows the state update.

Use the generated page-binding property or `SelectSectionsPage(int page)` method (for a group named sections) from application code. Both keep the binding and displayed page synchronized; controller-driven selection is silent. The generated `OpenDetails()` and `CloseDetails()` methods remain available and notify their normal lifecycle hooks. Setting `DetailsVisible` directly is silent. Dismissing the modal through a user action updates the property and all of its bound consumers, including a toggle or conditional panel that shares it. A bound page starts at its authored default index, and a bound modal starts closed, unless a declared property supplies a different default. Shared toggle bindings propagate changes through the existing property setter.

A button has one presentation action. Use a child button for an action in a repeat with row selection; a pooled template or competing row-root action is not supported. These actions use the original runtime's pages, modal stacking and transitions, not the editor-only popup placement, text-copy, navigation history, notice or accordion drivers. Fixed-size trigger-relative popup placement, repeat-row anchors and cascading ownership are available; viewport resizing and text-copy remain native-only. Runtime navigation history and alternate navigation are described below. Bound notices and disclosure are available as described below.

### Native lifecycle easing

The SDK-free Animator baker and optional LitMotion/VRCTween native presentation adapters share thirteen monotone lifecycle easing presets: linear plus in/out/in-out quadratic, cubic, quartic and sine. The same names apply to descendant lifecycle tracks, page roots and modal roots. For example, `enter: fade-scale-slide 240ms out-cubic` and `exit: fade-slide 160ms in-sine` are valid page/modal effects. Overshooting eases are reserved for other motion channels rather than driving native lifecycle alpha outside its authored range.

Native-only lifecycle scale effects accept `motion-scale-factor` (0.1–2, default .94). Native page/modal slide effects accept `motion-slide-x` and `motion-slide-y` (−2048–2048 UI units, default 0 and −16). For example:

```css
.detail-card {
  enter: fade-scale-slide 240ms out-cubic;
  exit: fade-slide 160ms in-sine;
  motion-scale-factor: .9;
  motion-slide-x: 32;
  motion-slide-y: 0;
}
```

Apply slide properties to a page or modal root, not its flow children. Page and modal scale effects also accept `motion-scale-origin` with any of the nine named origins (center, top, bottom, left, right and four corners). Omit it to preserve the authored pivot. The hidden pose offsets the rect rather than mutating its pivot or anchors; simultaneous slide and scale offsets are additive. Tween adapters measure the current rect when motion starts; Animator uses import-time rect dimensions, so exact origin compensation on subsequently resized canvases requires a tween adapter. Ordinary flow children retain their authored pivot to avoid competing with native layout. A property requires a corresponding scale or slide effect. Animator curves and both optional presentation adapters consume the same authored hidden-end poses. Typed runtime views use their existing view-wide profile below.

For native-only imports, set `reduced-motion="true"` on the root view to bake an accessible, effectively instant presentation variant. View and descendant lifecycle tracks, page/modal motion, notice fades and disclosure-height motion lose their durations and delays; navigation, dismissal, accordion grouping and notice dwell time remain. Animator retains a minimum one-frame clip for state and input gating. Timed notices still require a timer-capable optional adapter. This is an import-time preference, not automatic OS detection or a live native-only toggle, and it does not rewrite independently authored button-state transitions.

Fixed, non-cascading native dialogs without anchor/context dependencies can reverse an active open/close via the LitMotion or VRCTween driver's `Open()` and `Close()` methods, including dialogs with scoped descendant lifecycle tracks. The driver cancels the old tweens, retains current alpha/scale/position and retargets from that pose; scale channels omitted by the new effect return to settled values. A reversed exit-only descendant restores its authored pose over the longer of the parent entry duration and the existing child entry schedule, without extending that schedule. If both are zero it settles instantly. Enter-only descendants without an exit effect hold their live pose while the surface exits. Input remains gated until the final destination. Contextual/cascading dialogs and responsive fitting retain their existing transition gates. Native page navigation also retains its authored input gates, but a controller can call `Reverse()` on the LitMotion or VRCTween pages driver during a crossfade to return to the outgoing page. Both surfaces and their scoped descendant tracks retarget from the current pose; asymmetric root channels recover to their authored baselines. The reversal records a new visit, discarding any forward branch. Sequential transitions ignore this request; ordinary tabs, selects and history controls remain gated until the destination settles. Animator uses its authored state transitions rather than live-pose tween reversal.

### Typed runtime motion profile

Set a view-wide motion profile on either typed AUI runtime; unmentioned options retain the existing defaults. It controls view, page and modal transitions without changing the page/modal state machines.

```xml
<view name="Library" backend="native" show="fade-scale"
      motion-distance="40" motion-scale="0.92"
      motion-origin="top-left" motion-direction="up"
      motion-in-ease="out-cubic" motion-out-ease="in-sine"
      motion-in-duration="0.24" motion-out-duration="0.16"
      motion-page-duration="0.20" motion-modal-duration="0.18">
  ...
</view>
```

Distances are UI units (0–2048); scale is a factor (0.1–2); durations are seconds (0–10). Directions describe travel into the view (left/right/up/down); an explicitly directional page-transition retains its own direction. Nine named origins (center, edges and corners) are available. Scaling compensates position instead of changing the authored layout pivot. Easing names use the shared AUI transition easing list. On re-entry, an active outgoing surface continues from its current visual pose, and delayed completion events respect the latest due time. Select dropdown placement retains its own small transition.

Set `reduced-motion="true"` initially or call `SetReducedMotion(bool)` on the controller to complete current view/page/modal transitions and suppress subsequent runtime tweens; `IsReducedMotion()` queries the setting. Apply the preference to each controller/view that should honor it. This does not automatically read an OS setting or change independently baked Animator lifecycle tracks.

### Shared trigger-relative runtime popups

Use the existing modal stack for contextual menus with a transparent click-away scrim:

```xml
<button id="first" open-modal="actions" onclick="PrepareFirst">Actions</button>
<button id="second" open-modal="actions" onclick="PrepareSecond">Actions</button>
<modal id="actions" modal-presentation="popup" popup-side="below"
       popup-align="start" popup-gap="6" modal-margin="8"
       enabled="{actionsOpen}" show="fade-scale"
       style="anchor: center; width: 220; height: 120">
  <text text="{actionTitle}"/>
  <button close-modal="actions" onclick="ApplyAction">Apply</button>
</modal>
```

The open handler prepares typed state before displaying the menu. The popup follows its initiating trigger as layout or viewport changes, prefers its requested side, flips if the opposite offers more space, and clamps its fixed rectangle inside the inset viewport when it fits. `popup-flip="false"` disables flipping. The four sides use center, start or end alignment. `modal-dim` defaults to zero for this profile; the scrim still intercepts outside clicks. Dismissal updates the modal binding and lifecycle hook. If a visible view loses its trigger, the popup closes. Programmatic open uses the most recent trigger (initially the first authored opener) and refuses to open if it is inactive or disabled.

A popup can also be opened by a child button inside a repeat row. Its handler receives the existing slot-local row and should resolve the data record with the repeat's generated data-index helper. The compiler uses that row's physical anchor, not row zero. A popup with only repeated openers has no default trigger; click a row before opening it programmatically. Paging, virtual-window remapping, disappearing rows and page exits invalidate those anchors; a handler that changes the data index before returning does not open the popup. Controllers replacing a record in place without remapping the repeat must explicitly close its contextual overlay.

For a cascading menu, place a button with `open-modal="moreActions"` inside the parent modal and declare `moreActions` as another view-level anchored popup (typically `popup-side="right"`). All its openers must belong to the same parent modal. Cycles and pooled template openers are rejected. A child requires its parent to be open, and opening a sibling dismisses the existing descendant branch. Closing a parent closes descendants top-down, updating their bindings and invoking their close handlers even when the parent itself is changed silently. Back and click-away dismiss the top submenu first, leaving the parent visible; the existing scrim gates interaction behind that submenu. A non-dismissable child cannot be bypassed by Back. Avoid opening other overlays synchronously from descendant close handlers during a branch change; perform subsequent navigation after the branch has settled.

This typed profile retains fixed-size, centered modal geometry. Oversized popups align to the inset top/left. Use fade, fade-scale or none; sliding modal motion, viewport resizing and declarative text-copy remain unsupported here. Existing native-only presentation profiles are unchanged.

### Runtime navigation history and alternate navigation

A native-layout view with either typed runtime can opt into a bounded visit history per group:

```xml
<panel id="navigationHost" style="align: stretch; grow: 1">
  <select id="destination" bind="{sectionIndex}">
    <option value="library">Library</option>
    <option value="playing">Now playing</option>
  </select>
  <panel style="flex-direction: row; gap: 6">
    <button page-back="sections">Back</button>
    <button page-forward="sections">Forward</button>
  </panel>
  <pages id="sections" page-select="destination" default="library"
         page-history="16" style="grow: 1" onchange="SectionChanged">
    <page id="library"><text>Library</text></page>
    <page id="playing"><text>Now playing</text></page>
  </pages>
</panel>
```

History capacity is 2–64 visits, including the current page. Consecutive duplicate visits are ignored. Going back and choosing a different page discards the forward branch; a full history drops the oldest visit. Buttons are disabled when their direction is unavailable. The existing page transitions and `onchange` handler still run on user navigation. Use `GoBackSections()`, `GoForwardSections()`, `CanGoBackSections()` and `CanGoForwardSections()` from the controller. Direct writes to `SectionIndex` or the generated `SelectSectionsPage(int)` method also record visits, silently. Use these generated APIs rather than the low-level silent `SelectPage` call, which intentionally bypasses controller synchronization.

The selector must be a sibling with an integer binding and one fixed option per page, in page order. Its initial value follows the page default or a valid declared prop default. Put `onchange` on the pages group; do not resize the navigation option list from code. A group can instead use `page-nav` pointing at a sibling panel of ordinary page-link buttons (one per page). Those primary buttons automatically receive selected state; ordinary links outside that panel do not. Tabs remain supported, and independent groups maintain independent histories. History is local to a view instance and is not persisted.

### Bound runtime disclosure and notifications

In either typed AUI runtime, use a normal boolean binding for a disclosure toggle. Its sibling body is shown or hidden by that property; no second visibility binding or animator is necessary. Declare a bool prop with `default="true"` to start expanded, otherwise it starts collapsed.

```xml
<prop name="trackInfoOpen" type="bool" default="true"/>
<panel id="trackInfo" style="align: stretch; gap: 4">
  <toggle id="trackHeader" bind="{trackInfoOpen}" disclosure="trackBody">Track information</toggle>
  <panel id="trackBody" style="align: stretch">
    <text text="{trackTitle}"/>
  </panel>
</panel>
```

Set `TrackInfoOpen` from the controller or click the header. Both paths update the same typed property and native flow layout. Use `disclosure-group` on sibling section headers for an accordion; each header needs its own boolean binding. Opening one section closes its peers, including their bound consumers, without firing peer change handlers. At most one may declare a true default.

For a manual runtime notification, bind the notice panel's existing `if` property:

```xml
<button id="save" show-notice="saved" onclick="Save">Save</button>
<panel id="messages" style="align: stretch">
  <panel id="saved" notice="true" if="{savedVisible}" style="align: stretch; padding: 8">
    <text text="{saveMessage}"/>
    <button id="dismiss" hide-notice="saved">Dismiss</button>
  </panel>
</panel>
```

The controller can set `SavedVisible` directly. The button's typed handler can update `SaveMessage` before the notice is displayed. The same notice is reused, and its default is false unless explicitly declared otherwise. Keep these panels in native flow, outside repeats and pooled templates. Use `notice-duration` (0 or 0.016–2 seconds) to fade a notification in and out, and `notice-timeout` (0 or 0.016–120 seconds) to dismiss it after its entrance settles. Repeated show refreshes the dwell; expiry writes the same typed boolean property to false, updating other consumers. Use `disclosure-duration` (0 or 0.016–2 seconds) on a toggle for height animation. Its sibling body requires `clip="true"`, ordinary vertical stretch/start flow, and no competing height/grow/margin constraints. The current allocated height is measured at the start of each transition and preserved during reversal; native layout owns the settled height. Reduced motion settles animations immediately without disabling notice timeouts. Existing editor-only profiles are unchanged.

### Collapsible sections and accordions

In a native imported view (AUI Runtime off), give a toggle the ID of the panel that should expand and collapse:

```xml
<panel id="section" style="align: stretch; gap: 4">
  <toggle id="header" disclosure="body" checked="true">Advanced options</toggle>
  <panel id="body" style="padding: 8; gap: 6; align: stretch">
    <toggle id="monitor" checked="true">Monitor output</toggle>
    <text id="note" wrap="true">Settings are retained when collapsed.</text>
  </panel>
</panel>
```

Keep the body immediately after its header in a vertical section. The body can size itself from its contents and can contain nested sections. To create an accordion, put several section panels inside a shared panel and give their header toggles `disclosure-group="sharedPanelId"`. Only one may start checked. Use ordinary toggle styles to change the header appearance.

For animated expansion, set `disclosure-duration=".18"` and choose LitMotion or VRCTween. The panel measures its content at the current width and returns to normal layout when the animation finishes. The default Animator profile uses instant disclosure (omit the duration). Try **01 Feature Guides/DisclosureGuide.aui** or its animated counterpart in **02 Advanced Templates**.

### Notifications and banners

Place a notification panel in an ordinary vertical stack. It starts hidden. Use buttons to show it and dismiss it:

```xml
<panel id="messages" style="align: stretch; gap: 8">
  <button id="save" show-notice="saved">Save</button>
  <panel id="saved" notice="true" style="padding: 8; gap: 6; background: #28574F; border-radius: 6">
    <text id="savedText">Preferences saved</text>
    <button id="dismiss" hide-notice="saved">Dismiss</button>
  </panel>
</panel>
```

The panel is non-modal; other controls stay usable. Multiple notices can share a stack, and inactive panels take no layout space. Use a normal anchored container if you want a corner toast stack. For automatic dismissal, choose LitMotion or VRCTween and add `notice-timeout="3"` and optionally `notice-duration=".18"` for a fade. Showing the same notice again refreshes its timer instead of creating a duplicate. A zero timeout means manual dismissal. A manual notice needs a dismiss action. Native default views support instant manual notices without an additional component. Try **01 Feature Guides/NoticeGuide.aui** and its timed counterpart in **02 Advanced Templates**.

### Runtime tooltips

In VRChat and managed AUI runtime views, buttons, sliders, selects, toggles, tabs and inputs can contain a decorative tooltip panel. For example, with AUI Runtime enabled:

```xml
<slider id="level" bind="{level}" min="0" max="1" style="height: 32">
  <panel id="tip" tooltip-side="above" tooltip-delay=".35" tooltip-viewport="true"
         style="width: 180; height: 72; padding: 8; background: #263748; border-radius: 5">
    <text id="tipText" wrap="true">Adjust the output level.</text>
  </panel>
</slider>
```

Use one tooltip, with fixed positive dimensions, as the control's final child. For sliders and inputs it must be the only child; for selects put it after the options. Choose a side, delay in seconds and optional viewport fitting. Leaving or pressing the control dismisses the tooltip; opening a select also dismisses it. Tooltips do not intercept clicks or take space in the layout. Keep them out of clipped or scrolling ancestors. See `ProceduralRuntimeDemo.aui` in the VRChat demo.

See [the presentation sample instructions](../../Samples~/Presentation/README.md) for the template setup. The [technical presentation reference](../PRESENTATION-BACKENDS.md) documents the more advanced backend-specific behavior. Before shipping, test pointer exit, cancellation, popup boundaries and interactions at the Canvas size you intend to use. For VRChat, test in the client as well as ClientSim.


### Integrated typed presentation example

Import SignalDeskDemo from the VRChat Demo gallery or ManagedSignalDeskDemo from the managed Demo sample. Both use the same authored markup/controller and original PCM media sketches. The sample combines reusable procedural covers, page history, row context, cascading overlays, typed playback state, disclosure, timed notices and reduced motion. The player cover uses the current track's bound title; the player and footer instantiate one transport-button template with the same typed playback label. Both volume sliders share the same typed gain property and update each other immediately through the existing silent setter. A writable slider does not require an `onchange` handler to publish its bound value. For shared slider/select bindings, use compatible numeric ranges or option indices; an explicit float prop default supplies the initial shared slider value, otherwise the first fixed slider supplies it. The nested track tools menu is a parameterized modal component: its local Back action resolves to the instance, while its favorite action addresses the enclosing contextual branch. See the sample README for local AudioSource setup and the interaction checklist.
