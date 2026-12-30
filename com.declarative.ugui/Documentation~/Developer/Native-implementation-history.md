# Historical native authoring notes

These notes preserve the original development sequence and technical rationale. Some limitations, release numbers, sample paths and verification statements describe earlier versions. For current authoring instructions use the [user guide](../User/README.md); for exact behavior consult the current implementation.

# Declarative uGUI

Editor-only native uGUI authoring for Unity 2022.3 LTS. Targeted at VRChat world authors, but the base package has no VRC SDK reference. This is a source preview, not a Unity-qualified release. See [validation status](../VALIDATION.md).

## Original AUI runtime

This repository contains three packages. Install the base alone for ordinary Unity, and additionally install `com.declarative.ugui.vrchat` in a Worlds SDK project to opt into the original AUI runtime. The optional package restores the upstream runtime sources, theme, language resources, editor tooling and test gallery. Select **AUI Runtime** on an `.aui` importer to use its full compiler and original runtime builder. The original solver is the default for these views. The limited `backend="native"` runtime path uses Horizon-derived groups rather than the AUI geometry solver; see the [parity audit](../UPSTREAM-PARITY.md) for restrictions and unverified paths. Source and Udon program preparation happen outside import. The base and VRChat packages use the same `.aui` ScriptedImporter and no prefab sidecars. This is not yet full parity or a Unity-qualified release.

## Install and try

1. Extract `com.declarative.ugui` from the release archive into your project's `Packages/` folder (embedded UPM package), or use Package Manager → **Add package from disk** and choose its `package.json`. Do not install alongside upstream AUI: they share the `.aui` / `.auis` file extensions and the AUI Core assembly name. Horizon need not be installed.
2. Make sure the project has uGUI and TextMeshPro; the manifest requests Unity 2022.3-compatible packages. If necessary, use Window → TextMeshPro → Import TMP Essential Resources. No example fonts are bundled.
3. In Package Manager select Declarative uGUI → Samples → import **Native UI examples**. Alternatively copy `Samples~/Native` under `Assets/`.
4. Select `AudioBrowser.aui`. **Drag the `.aui` itself into the scene**; its main imported asset is a GameObject prefab. There are no generated prefab sidecars. In the importer Inspector choose World Canvas (default) or Component, set world scale or default TMP font, and click Apply. The settings live in the source `.meta` file. Only one output mode is imported per source.
5. World Canvas uses a normal Transform placement root and a sized child Canvas with CanvasScaler and GraphicRaycaster. Resize the `DUI World Canvas` child for native reflow; baked panels retain their authored dimensions. In Component mode, drag the imported asset under a scene Canvas, or select the Canvas in the Hierarchy and use Tools → Declarative uGUI → Scene authoring → Place component instance to initialize its RectTransform size from the source. Edit the source or dependencies and let Unity reimport. The separate Scene authoring window also offers Apply to editable scene hierarchy, with Undo on demand. It resolves the target Canvas from the current Hierarchy selection and never stores a scene reference in an importer. The asset Inspector is only for import settings, grouped diagnostics and source inspection. A separate EventSystem/input configuration is needed for interactions.
6. `StatusChip.prefab` is the only authored prefab input in the samples; it is not generated. The default source sizes are AudioBrowser 720×450, NativeHud 480×270, BakedCard 300×120, MonitorPanel 500×300. MonitorPanel demonstrates layered texture composition and actual native Slider/Toggle interactions.
7. For VRChat only: Tools → Declarative uGUI → VRChat world tools. On a world-space Canvas, add the SDK UI shape/collider; wire a Button to an existing UdonBehaviour's `SendCustomEvent` if desired. The example is a UI authoring demonstration, not a functioning audio player. It contains ordinary Buttons with no project-specific event targets.

## Diagnostics

The native/baked authoring profile accepts literal labels and shared stylesheets without AUI117/AUI206 advisories or unused-class Udon font-weight warnings. Unknown classes, malformed markup, invalid styles, missing assets and other actionable diagnostics are retained. The importer preserves severity and source positions, groups duplicate messages in the Inspector, and logs only actual errors on a failed import. Warnings and informational messages are collapsed by default; errors are expanded. The optional runtime host also omits the literal-text and unused-class informational messages; actual runtime diagnostics remain enabled.

## Syntax

```xml
<view name="Panel" id="root" width="480" height="200">
  <style>
    view { gap: 8; padding: 12; background: #263748; }
    .row { flex-direction: row; gap: 6; align: center; }
    .action { width: 90; height: 36; background: #446F81; }
  </style>
  <panel id="actions" class="row">
    <text id="status" style="grow: 1; min-width: 30">Ready</text>
    <button id="play" class="action">Play</button>
  </panel>
</view>
```

Name the file `Panel.aui`. AUI's actual markup, stylesheet, variables, cascade, utility classes, analysis and inline-component expansion are reused. The native profile uses **AUI syntax**, not general CSS/HTML: `flex-direction`, `justify`, `align`, `grow`, `shrink`, `wrap`. An explicit unique ID is mandatory for every emitted element. Literal text belongs inside tags; no localization keys are needed. `<link href="Common.auis"/>` imports a reusable sheet; an unlinked `Panel.auis` sibling is also recognized. Use `.class` selectors and tag selectors; inline style wins. Reuse `<component>` and `<prop>` from AUI, with explicit usage IDs and explicit IDs in the template. Child IDs become `usage_child`.

| Tag | Generated objects/components |
|---|---|
| `view`, `panel`, `div` | RectTransform; Image; Horizontal/VerticalLayoutGroup or GridLayoutGroup |
| `text` | TextMeshProUGUI, literal text; `wrap`, `ellipsis`, `rich` flags |
| `button` | Image, Button, literal caption or explicitly authored children; `disabled` flag |
| `image` | Image with exact local `src`, `mode="simple/sliced/fit"` |
| `scroll` | ScrollRect, masked viewport, vertically fitted content, VerticalLayoutGroup and auto-hiding scrollbar (`scrollbar="hidden"` to omit) |
| `rawimage` | RawImage with local Texture or RenderTexture `src` |
| `slider` | Native Slider, literal `min`, `max`, `value`, `step` (0 continuous or 1 integer), `disabled` |
| `toggle` | Native Toggle, literal label, `checked="true/false"`, `disabled` |
| `prefab` | Managed layout wrapper around referenced RectTransform prefab or imported component (`src`) |
| `spacer` | Fixed `size` or flexible space on the parent's main axis |

Asset paths are exact `Assets/...`, `Packages/...` or relative to the source. Sprite references must resolve to a single Sprite asset. `material="..."` on visual elements and `background: sprite(...) material(...) #FFFFFF` remain supported. No runtime asset lookup or markup parsing occurs.

## Typography

Use any existing TMP font asset (not a raw TTF/OTF file). Apply a default font in the `.aui` Inspector, a `font-family` in shared styles, or `font-asset` directly on a label. For example, put the following in a shared `.auis` file and link it from views:

```css
@font-face {
    font-family: Interface;
    src: url("Assets/Fonts/Interface Regular SDF.asset");
    font-weight: 400;
}
@font-face {
    font-family: Interface;
    src: url("Assets/Fonts/Interface Bold SDF.asset");
    font-weight: 700;
}
view { font-family: Interface; font-size: 18; }
.heading { font-weight: 700; font-size: 28; letter-spacing: 1; }
.caption { font-style: italic; line-spacing: 2; }
```

Use your actual asset paths. `font-family` can also be a quoted path directly; it inherits through the layout hierarchy. `font-asset` on a text or button overrides the cascaded family. `font-family: default` restores the importer/TMP default. `font-material` references a compatible TMP material preset (including button labels); `none` restores the selected font's material. A text element's `material` attribute takes precedence over `font-material`; a button's `material` attribute is still its background material. TMP character and line spacing units are used, not CSS em or pixel semantics. The existing AUI `font` shorthand only sets weight and size. Supported weights are 400/500/600/700; physical `@font-face` assets are selected by preferred style and closest weight (last declaration wins on ties), and use normal TMP weight to avoid double emboldening. An explicit italic face avoids synthetic italics. For direct asset references, TMP's own weight table/synthetic styles apply. No web fonts, external URLs or font binaries are bundled. Relative paths in font-face declarations and direct stylesheet properties are resolved from the declaring stylesheet; use project-relative paths in CSS variables shared across folders. The editor validates missing assets and incompatible material atlases. The baked backend measures labels with the selected TMP asset and spacing; the headless compiler uses approximate metrics.

### Multimedia labels (preview.15)

Both editor-only layout backends support TMP rich text in a single label. Escape angle brackets in AUI content; the original AUI parser decodes entities, then TMP interprets the resulting tags. Raw nested TMP tags are not AUI elements.

```xml
<text id="instruction" rich="true" wrap="true" valign="top"
      sprite-asset="Assets/UI/ControlIcons.asset">
  &lt;b&gt;Confirm&lt;/b&gt; &lt;sprite name="Confirm"&gt;
  &lt;br&gt;&lt;color=#649ACA&gt;Select an option.&lt;/color&gt;
</text>
```

Use a TMP Sprite Asset created from your own icon atlas (not a Texture or Unity Sprite), with `sprite-asset` pointing to its local asset path. Use `sprite-asset="default"` to require the project's TMP default sprite asset, or omit it to use TMP's default lookup. Missing explicit assets are diagnosed. Name/index tags resolve within that atlas. Prefer one atlas per label to reduce additional draw calls; arbitrary named Resources atlas tags are not dependency-resolved by the importer. TMP handles inline wrapping, bold/italic, colours, size changes, line breaks and fallback glyphs. `valign="top|middle|bottom"` combines with the existing horizontal `text-align`. The importer uses the same font, material and sprite asset when measuring baked rich text, including size spans and line breaks; headless measurements and the original optional runtime retain their approximation. Japanese wrapping and fallback glyph coverage use the project's TMP settings and font assets; no separate CJK font or line-breaking implementation is bundled.

Try `RichGuide.aui` in the presentation samples. Its inline symbol uses sprite index 0 of the project default atlas; configure a TMP default Sprite Asset (included with TMP Essentials) to see it. Replace that label's reference with your own icon asset as needed. Rich text is intended for authored content, not unsanitized player input. The new attributes are editor-only, not original AUI runtime bindings. No new runtime components or generated sidecar assets.

## Layout contract

Native default is column; rows use `flex-direction: row`. Gap, integer padding, start/center/end main-axis justification and cross-axis start/center/end/stretch map to Unity LayoutGroups. `width` and `height` are preferred absolute units, fixed by default (`shrink: 0`). `shrink: 1` permits compression to `min-width`/`min-height` (or zero if no explicit min on a fixed size). Intrinsic/auto sizing defers to Unity/TMP. `grow: N` shares surplus main-axis space using LayoutElement.flexibleWidth/Height. Cross-axis auto sizes stretch only when `align: stretch`. `max-width`/`max-height` support capped explicit preferred sizes with no growth on that axis; native groups cannot enforce a general dynamic max constraint. `wrap: true` maps to a flexible GridLayoutGroup for **uniform fixed-size cells**, in a row with `align: start`. It is not arbitrary flex wrapping. Vertical ScrollRect uses a ContentSizeFitter on content only, not on an object driven by its parent layout group. Scroll viewport needs an explicit height or vertical grow.

Native CSS outside that subset and the presentation extensions below is rejected, including percentages, margins, runtime bindings, general max constraints, nonuniform wrapping, CSS-style `space-between`, unsupported tags and properties. Use a growing spacer for separation. Use prefab controls for inputs or custom widgets. Native sliders and toggles use UnityEvents and literal initial values; original runtime bindings remain in the optional AUI runtime. Native overlays fill or anchor within the padded content box without occupying flow space; see Layered presentation below. Rounded panel/button/scroll backgrounds and borders use original AUI nine-slice sprites (discrete radii 4/8/12/16/24); explicit local background sprites take precedence. Named AUI sprites, e.g. `background: sprite(Rounded8) #101A24`, also resolve. See [Horizon audit](../HORIZON-AUDIT.md). The authoring profile intentionally rejects unimplemented AUI runtime features rather than silently generating a different UI.

Use `backend="baked"` on the root to use AUI's original static solver. It emits fixed RectTransforms (no layout scripts or runtime parser), accepts the supported absolute placement/margin/percentage/advanced wrapping subset, and uses selected TMP fonts for editor measurement. Baked mode currently excludes scroll and nested prefab nodes; text wrapping, visibility and positions are fixed at generation. For static image measurement specify width/height. The base package does not run the original Udon solver; install the optional SDK integration for the restored original dynamic runtime.

## Stable regeneration and ownership

Generated names carry stable IDs: `DUI|id|tag`, helper names `DUIPART|id|role`, and the scene root carries its source GUID. A disabled source marker identifies a generated prefab even if Unity renames its root. Do not rename these objects or edit their IDs unless deliberately replacing an element. Ordinary children without a reserved name are opaque and preserved, as are unrelated components. Generated sibling order is authoritative, manual children retain their relative order after generated children; put an unmanaged `LayoutElement.ignoreLayout` on manual children that should not participate in flow.

Imported `.aui` assets are read-only generated prefabs, analogous to imported models. Keep the `.aui` and its `.meta` under version control, plus source stylesheets and referenced assets. Unity owns imported local IDs. Stable generated names and a constant importer object identifier are used to support compatible instance overrides across reimports; insertion/deletion, scene UnityEvents and resizing regression tests are included, but not yet run in Unity. Changing output mode, renaming/reparenting nodes or changing component types can change local IDs. Do not switch output mode on assets already referenced by a scene without reviewing references. If import fails, diagnostic metadata replaces the failed prefab output; retention of the last good imported hierarchy is not guaranteed. Work on source changes with version control. Store hand-authored wiring in scene instances or an explicitly authored wrapper/variant, not the imported asset. No automatic cleanup of legacy generated sidecars is provided.

When `<prefab src="...">` is imported, the referenced control is materialized into the output hierarchy, with an artifact dependency for reimport. This avoids assuming that Unity 2022.3 preserves nested prefab instance links in ScriptedImporter output. The imported `.aui` itself can be used as a component prefab; actual nested-prefab and variant behavior requires Unity validation. Direct scene authoring instead uses linked nested instances and updates existing objects by ID with Undo, retaining unrelated children/components and `keep="layout visual text active control"` groups. Manual direct scene updates report deletion conflicts. These `keep` flags apply to direct scene regeneration, not to read-only imported prefab source objects. Ordinary prefab instance overrides use Unity's own semantics.

## Layered presentation (preview.10)

Import the **Layered presentation guide** sample. Start with `00 Start Here/PresentationShowcase.aui`: drag its imported GameObject into a scene with an EventSystem. The default Animator backend works without optional packages. `01 Feature Guides` contains individual procedural examples, `02 Advanced Templates` contains opt-in tween-backend text templates, and `03 Resources` contains shared styling, sound and sprite test inputs. See the sample README for setup and migration.

The editor-only native backend now uses the original AUI `position: absolute`, `anchor`, and `top/right/bottom/left` properties to create out-of-flow RectTransforms. They do not contribute to layout measurement or sibling allocation. Each dimension must be fixed or stretch between opposing edges (or `anchor: fill`). Insets use the parent's content box, including padding. Anchor names and precedence follow the upstream baked solver. Later siblings paint over earlier siblings. Flow and uniform grid cells may coexist with overlays; direct overlay children of a ScrollRect are rejected (nest inside a content panel). No arbitrary percentage or intrinsic overlay sizing, min/max or flex properties on overlays. All overlay-only containers need a size from their own flow/anchor constraints.

`clip="true"` on a non-scroll container enables RectMask2D. `opacity: 0..1` applies a CanvasGroup to the node and descendants. Opacity does not disable raycasts. For direct scene authoring, explicitly reset with `clip="false"` or `opacity: 1`; omitted fields leave existing manual components untouched. Deleting a scene element with a CanvasGroup remains conservatively conflict-checked. Imported assets are reconstructed from source every import.

Buttons may have literal text or explicit child elements (not both). Child layout uses normal flow and overlay rules. The parent Image is the hit area and targetGraphic; ordinary decorative image/text/panel children do not raycast. An explicit `background: none` makes a transparent hit region. Do not nest interactive controls inside a button. Example:

```xml
<button id="browse" class="menu" style="height: 34; flex-direction: row; gap: 8; padding: 4 10; align: center">
  <image id="symbol" src="Symbol.png" style="width: 22; height: 22"/>
  <text id="label" style="grow: 1">Browse</text>
  <text id="arrow">›</text>
</button>
```

```css
.menu { background: #284568; transition: background 120ms linear; }
.menu:hover { background: #527DA8; }
.menu:pressed { background: #18314D; }
.menu:selected { background: #406489; }
.menu:disabled { background: #55616E; }
```

Or use `background: sprite(MenuNormal.png)` plus sprite backgrounds for each state. This uses upstream AUI state resolution and native Selectable SpriteSwap. Sprite states must share tint, have valid sprites, and swap instantaneously. Color-only changes use ColorTint, with optional linear background duration. Unspecified states fall back to the normal background. For richer state changes, opt into the animated state system described below. Without opt-in, other state properties and combined sprite/tint changes are diagnosed. Explicit `transition: none` without state rules disables a previously configured transition in direct scene authoring. With state rules, `transition: none` means instant change. Both editor-only native and baked modes support these skin rules. The optional original AUI Runtime retains its existing state and animation features, and its native layout remains separately restricted; it rejects the native-only clipping and motion attributes. No generated sidecars are written.

## Multi-target state animation and sprite sequences (preview.11)

Use `animate="true"` on a button to compile its normal/hover/pressed/selected/disabled styles to the selected presentation backend. Animator is the dependency-free default; VRCTween and LitMotion are optional. Add `state-owner="button"` to any visual descendant whose pseudo-state rules should follow the nearest animated button. These are the original AUI simple-selector state dictionaries, not CSS descendant combinators. One hit region can affect many independent graphics and labels. A plain button still uses the cheaper ColorTint/SpriteSwap path from preview.10.

```xml
<button id="open" class="tile" animate="true" clip="true">
  <image id="art" src="TileNormal.png" class="art"
         frames="TileNormal.png;TileLit.png" frame-rate="5"
         frame-state="hover" state-owner="button"/>
  <panel id="shine" class="shine" state-owner="button"/>
  <text id="caption" class="caption" state-owner="button">Open</text>
</button>
```

```css
.tile { height: 49; background: none; transition: all 120ms linear; }
.art { anchor: fill; }
.art:hover { scale: 1.025; }
.art:pressed { scale: .97; }
.shine { anchor: fill; background: #BDEAFF; opacity: 0; }
.shine:hover { opacity: .1; }
.caption { position: absolute; left: 47; right: 8; top: 0; bottom: 0; }
.caption:hover { color: #FFFFFF; }
```

- Supported state properties: `background` (Image tint/sprite, not material), `color` (TMP caption), `opacity` (CanvasGroup), `scale` (uniform local scale). For an `image`, change its tint with `background` and use `frames` for sprites. Missing state declarations restore normal values. Animate a decorative child rather than scaling the hit region if the hitbox must remain fixed. Layout geometry is never animated. Unsupported properties are diagnosed.
- The owner has one shared `transition: all 120ms linear` (or `none`). Animator uses a native fixed-duration blend. The tween backends cancel old handles and interpolate from the current value to the new state; sprite changes are discrete and immediate. This is not the original per-property easing implementation. No per-target timing, nonlinear easing, arbitrary cross-tree targets or nested animated button controllers in this backend.
- `frames` on an image is an ordered semicolon-separated list of 2–240 local Sprite paths; `frame-rate` is 1–60, default 12. `frame-state` is `normal`, `hover`, `pressed`, `selected`, `disabled` or `all` (default). A state-specific sequence requires `state-owner="button"`. Outside an animated button, omit `state-owner` to make an autonomous looping image. Several sequences can play in the same button state if they have the same cycle duration. Frame rates and loop timings are authored, not inferred from an ANG file. Sliced animated images are unsupported. Every referenced sprite is an import dependency. Use `transition: none` when exact frame switching at a state boundary matters.
- In Animator mode, all controllers, clips, state machines and transitions are imported `.aui` subassets with stable keys derived from the explicit owner ID. No `.anim`, `.controller` or `.prefab` sidecar files. The generated Animator is built-in Unity; no Udon or new runtime script is necessary. This path is supported only for imported views, not the direct editable scene regeneration action. Leave the AUI Runtime importer toggle off; the separate runtime retains its original state/tween implementation and rejects these native-only attributes.
- In Animator mode, each animated control adds an Animator that can evaluate even when idle. Use the existing cheap native transitions for simple skins and measure real VRChat performance before adding animation everywhere. The native Animator graphs and imports are not Unity-qualified yet.

Import **Layered presentation guide**, then drag `MotionGuide.aui` directly into the scene and enter Play Mode with an appropriate EventSystem. Eleven category tiles exercise procedural surfaces, highlight and caption independently of the hit region; one tile is disabled. This is a visual interaction benchmark, not a functioning help browser. Entrance/exit sequencing and stagger are covered by ArrivalGuide below; coordinated page navigation and tooltips remain separate work.

## Entrance, exit and stagger

A new presentation schedule is resolved once from the existing AUI cascade, separate from layout. All backends consume the same schedule. Use `.aui` importer **Presentation backend** (stored in `.meta`) to select Animator, VRCTween or LitMotion. Leave AUI Runtime off for this profile. Simple native ColorTint/SpriteSwap buttons remain unchanged; the selector applies to both lifecycle and richer `animate="true"` state/sequence motion. No per-view C#, `.anim`, `.controller` or `.prefab` sidecars are produced. The optional VRChat backend ships separate reusable UdonSharp programs for lifecycle and state motion, compiled by the SDK.

```css
.menu-list { stagger: .045; }
.menu-row {
    enter: fade-scale 220ms out-quad;
    enter-delay: .12;
    exit: fade 140ms in-quad;
}
```

```xml
<button id="close" motion-action="exit">Close</button>
```

- `enter` and `exit`: `fade` or `fade-scale` (94% of base local scale when hidden), then 16ms–10s duration, `linear`, `in-quad`, `out-quad`, or `in-out-quad`. Use `none` to opt out. `enter-delay`, `exit-delay`, and `stagger` are decimal **seconds** (0–10). Stagger applies to directly animated children in markup order, independently for entry and exit. It does not implicitly accumulate ancestor delays; specify those on targets as needed. Up to 256 targets and 60s total per direction. No animated geometry or per-frame script interpolation for lifecycle tween adapters. Conflicting lifecycle and state writes on the same target/property are rejected. Only imported views are supported, not direct scene regeneration or the upstream AUI Runtime host.
- Enter plays on activation. A root CanvasGroup gates input until all entrance tracks finish. Exit blocks input immediately; after the last exit track, the whole view is hidden (alpha zero, still active). Reopen by calling `Enter()` on the tween driver (in Udon, `SendCustomEvent("Enter")`), by setting the Animator `Enter` trigger, or by deactivating/reactivating the whole view. The Animator uses fixed sampled clips: interrupting one may snap to the other clip's initial pose. Tween adapters cancel their own handles and reverse from current values for channels with matching effects; omitted channels restore or hide as specified. No arbitrary slide/size tween on layout-driven RectTransforms yet. CanvasGroup gates only the uGUI input path, not colliders in the scene.
- **Animator:** built in, no dependencies, one lifecycle Animator with imported clips. **VRCTween:** install the existing optional `com.declarative.ugui.vrchat` package and Worlds SDK 3.10.4+; select VRCTween, Apply, and use **Prepare VRCTween runtime program** if not compiled. The Udon driver calls SDK-native `TweenFade`, `TweenScale`, `SetDelay`, and `DelayedCall`. One lifecycle Udon behaviour per view, no per-frame polling in that driver. **LitMotion:** install the separate `com.declarative.ugui.litmotion` package in non-VRC projects, and its upstream 2.0.2 dependency (see its README). One lifecycle MonoBehaviour per view dispatches real LitMotion value bindings with explicit handle cancellation. No LitMotion reference in base/VRChat packages.
- `ArrivalGuide.aui` uses eleven procedural category tiles and demonstrates staggered, skinned entrance/exit without any per-button Animator. The default produces one lifecycle Animator; selecting either tween backend should produce zero Animators for this sample. `MotionGuide.aui` tests multi-target procedural states using whichever presentation backend is selected. `InteractiveGuide.aui` combines both sets of effects. All use procedural chrome; independent sprite fixtures remain under 03 Resources. Source-level implementation and tests are included; Unity, actual Udon compilation, LitMotion play mode and comparative performance remain unverified.

See the [backend comparison procedure](../PRESENTATION-BACKENDS.md).

## Source and licenses

See `NOTICE.md` and `Licenses~/SOURCE-MAP.tsv` for exact pinned upstream commits and file-by-file provenance. The AUI Core and upstream LSP are MPL-2.0; the adapted Horizon layout and VRChat editor helpers are Apache-2.0. This package's other new source files are MPL-2.0. Original font and icon notices are preserved, but unused font/icon assets and dashboard modules are excluded. Upstream documentation in `Documentation~/` is historical reference, not the supported feature list of this package.



## State motion without Animators (preview.13)

Set **Presentation backend** to VRCTween or LitMotion with AUI Runtime off. The existing `animate="true"`, `state-owner="button"`, `frames`, `frame-rate`, `frame-state` and pseudo-state syntax is unchanged. The base importer resolves the five state poses and sequence tables once; one state-motion driver per view consumes the plan. If lifecycle effects are also present, that view has a separate lifecycle driver (two total, zero Animators).

- Each animated button keeps its actual native Button and hit graphic. A zero-area, non-raycast, layout-ignored child Image becomes its `targetGraphic`; native SpriteSwap publishes one of four shared state-token sprites (normal is null). The driver reads this in LateUpdate and checks active/interactable status, so selection, pointer precedence and parent CanvasGroup gates follow uGUI rather than a duplicate pointer state machine. No EventTrigger is attached; scrolling and parent drag propagation are not intercepted. Do not use `Button.image` to access artwork or change `targetGraphic`/spriteState on animated tween buttons; instead reference the visible Image on the button or authored visual descendant. This signal is an implementation detail, not a user-facing skin.
- Changed alpha, scale, background tint and TMP text colour dispatch real library tweens; outstanding per-channel handles are cancelled on interruption and disable. Background sprite swaps are instantaneous. Idle states do not dispatch tweens or repeatedly write properties. Sprite frames use the elapsed scaled time since state entry, not an Animator or a tween per frame. State-specific sequences restore their authored base sprite when inactive; autonomous loops are supported. Unchanged frames are skipped. At timeScale=0, tween time and sprite progression pause. The state scan still runs once per rendered frame; sub-frame pointer changes may be coalesced. It is not a zero-cost idle system, and Udon scanning/extra signal components must be profiled against the Animator path.
- `InteractiveGuide.aui` combines all eleven animated tiles with entry/exit/stagger on separate ancestor layers. It should generate twelve Animators using Animator, or one state driver plus one lifecycle driver using the selected tween backend. These are expected counts from source, not measured results. `MotionGuide.aui` isolates state-motion cost; `ArrivalGuide.aui` isolates lifecycle cost. See `Documentation~/PRESENTATION-BACKENDS.md` for qualification and profiling.
- The common syntax still requires equal cycle periods for simultaneous sequences within a single button state, retaining Animator interchangeability. The tween scheduler itself indexes each sequence independently. No new runtime dependency for the default Animator path, no per-view sidecars. The new VRCTween state program must be compiled and its SDK-exposed `Image.overrideSprite` and `Selectable.IsInteractable` accessors qualified in the target Worlds SDK; no SDK compilation or Unity execution was possible here.

For the runtime integration and qualification changes, see [Runtime qualification](../RUNTIME-QUALIFICATION.md).


## Coordinated page navigation

The native importer now supports AUI's existing `pages`, `page`, `tabs` and `tab` elements, using the upstream analyzer for page membership, default selection and tab references. Example:

```xml
<panel id="chapterHost" style="width: 480; height: 300; align: stretch; gap: 8">
  <tabs id="navigation" for="chapters" style="flex-direction: row; height: 32; gap: 6">
    <tab id="overviewTab" page="overview" style="grow: 1">Overview</tab>
    <tab id="settingsTab" page="settings" style="grow: 1">Settings</tab>
  </tabs>
  <pages id="chapters" default="overview" mode="crossfade" page-duration="0.24"
         style="grow: 1" clip="true">
    <page id="overview" style="padding: 12"><text id="intro">Welcome</text></page>
    <page id="settings" style="padding: 12"><toggle id="music" checked="true">Music</toggle></page>
  </pages>
</panel>
```

The viewport is a native flow item with explicit size or stretch/grow sizing; each page fills its content rect and lays out its own children. Keep the tabs and pages directly inside a dedicated panel or div, with exactly one tab per page and 2–8 pages. Native tab labels or composite decorative children use the existing Button builder and standard ColorTint/SpriteSwap styling. The selected tab is non-interactable and uses its disabled skin. The source default is visible in the prefab preview. Inactive pages are inactive GameObjects; their controls are retained rather than recreated.

`mode="crossfade"` fades the outgoing and incoming page concurrently; `mode="sequential"` fades out over the first half and in over the second. `page-duration` is the total number of seconds (0.04–2, default 0.24). During a transition the strip and both pages are non-interactable and block no raycasts. Each direction has a short, explicit transition clip and a stable destination state. Tab requests are wired using a persistent native Animator trigger; navigation is locked during transitions, not designed for arbitrary interruptible external requests. The Animator backend uses one native Animator, no custom update loop or Udon code, and all controller/clip subassets remain inside the imported .aui. Existing lifecycle and state-animation backends continue to operate elsewhere in the view. Page navigation uses the selected presentation backend. VRCTween and LitMotion each generate one driver per group, no Animator or animation clips for the pages, and no polling.

This first editor-only navigation profile supports native layout only, not direct scene regeneration. Nested groups may live inside a page, with separate hosts and explicit tab references. The group owns page geometry, visibility, opacity and input gating; descendant effects use scoped lifecycle schedules. See NestedNavigation.aui in 01 Feature Guides. Use a named sibling panel with page-nav and native page-link buttons for grouped master-detail navigation, or add page-local page-link shortcuts to a conventional tab group. See MasterDetailGuide.aui. Original optional AUI runtime pages remain unchanged. The new `page-duration` attribute is specific to the editor-only importer and is rejected by the original runtime rather than ignored. Import the `PageGuide.aui` sample and switch between its three chapters; the settings toggle should retain its value after visiting another chapter. Unity qualification is still required.


### Tween navigation (preview.17)

Select VRCTween or LitMotion in the importer to use the corresponding page driver instead of the Animator pair clips. The same markup, default page, tab styling, crossfade and sequential durations apply. With VRCTween, Prepare VRCTween runtime program also compiles the page driver. The original optional AUI runtime still owns its existing navigation separately.

Each tween group creates two fade handles and one completion handle only during a transition. Requests for the current page, invalid indices and requests while moving are ignored. The outgoing and incoming pages remain active during the fade; all other pages are inactive. The tab strip and page interactions remain gated until completion. Disabling a group mid-transition cancels its handles and settles on the requested destination, preserving its controls and selected page when enabled again. Tween timing follows the existing libraries' default scheduling, not Animator's explicitly unscaled update mode.

Use PageGuide.aui with each backend to compare the same composition; expect zero page Animators or clips with the tween adapters. No timing or CPU improvement is claimed until profiled in Unity and VRChat.


## Native dialogs and popup menus

Use AUI's existing modal element and a declarative button action in a native (editor-only) view:

```xml
<button id="open" open-modal="options">Options</button>
<modal id="options" modal-presentation="popup" modal-duration="0.2"
       enabled="false" dismissable="true"
       style="position: absolute; right: 16; top: 56; width: 240; height: 180; padding: 12; background: #334F70">
    <button id="details" close-modal="options">Details</button>
    <button id="cancel" close-modal="options">Cancel</button>
</modal>
```

For a dimmed dialog, omit `modal-presentation` (default `dialog`) and use `anchor: center` with fixed width and height instead of absolute offsets. A popup has a transparent, full-view outside-click shield. Both modes disable interaction with content beneath the overlay throughout opening, open and closing states. `enabled` sets initial visibility, and `dismissable` controls outside-click dismissal. Non-dismissable overlays need an explicit close action. The generated dialog and shield appear at the end of the view hierarchy and are inactive when closed. The controls retain their state across open/close cycles.

Animator, VRCTween and LitMotion use the same authoring model. The Animator backend generates four states and clips inside the imported asset; the tween adapters use an event-driven driver, two fades and a completion timer, with no idle polling. The optional VRChat adapter's Prepare VRCTween runtime program action includes the new modal program. This is local UI behaviour, not networked state. Requests during a tween transition are ignored; disabling a tween-driven view settles the destination.

Animator supports one explicitly placed direct-child modal per view. The tween backends also support multiple overlays, anchored popups with flipping/clamping and submenu branches; LitMotion restores focus. The shield captures outside clicks only within the view. Editor-only modal action attributes are not available in the original AUI runtime, whose existing modal API is unchanged. Do not combine independent lifecycle animations inside the overlay with its visibility tracks. No generated prefab sidecars. Try ModalGuide.aui and PopupGuide.aui in the presentation samples.

See [Procedural panel styling](../PROCEDURAL-STYLE.md) for SDF panels and the ProceduralGuide sample.


## Contextual tooltips

A tooltip is a decorative panel at the end of an animated composite button:

```xml
<button id="info" animate="true" style="width: 120; height: 40; transition: all 140ms linear; background: #334F70">
  <text id="caption">Information</text>
  <panel id="tip" tooltip-side="above" tooltip-gap="8"
         style="width: 180; height: 64; padding: 8; background: #E6EEF6; color: #21334A">
    <text id="hint" wrap="true">Open the information page.</text>
  </panel>
</button>
```

Use above, below, left or right with a nonnegative gap in layout units (default 6). The tooltip uses fixed positive dimensions, stays out of normal flow and follows the button's native RectTransform anchors. It never accepts raycasts or interaction. The compiler generates opacity targets for the existing hover and selected states; normal, pressed and disabled states hide it. A selected button may retain its tooltip until selection changes. The same state blend duration and existing Animator, VRCTween or LitMotion state driver apply; no separate tooltip driver is introduced.

Use one tooltip per animated button and decorative content only. Avoid clipped/scrolling ancestors and leave sufficient room on the chosen side. For delayed hover and automatic flipping/clamping, use `tooltip-delay` and `tooltip-viewport` with a tween backend. The tooltip remains in its authored hierarchy. For editor-only authoring, use TooltipGuide.aui. The original AUI VRChat and managed runtimes also support contextual tooltips on buttons, sliders, selects, toggles, tabs and inputs via their existing pointer signals. Use a single final decorative panel or div; for a slider or input it is the only child, and for a select it follows the options. In these runtimes hover starts the delay, leaving or pressing dismisses it, and opening a select cancels it. Viewport fitting clamps to the view; clipped/scrolling ancestors remain unsupported. A runtime tooltip never participates in flow or select option capacity. See the ProceduralRuntimeDemo gallery.

For cascading menus, delayed tooltips, button sound cues and select-driven page navigation, see [Presentation backends](../PRESENTATION-BACKENDS.md). `CascadeGuide.aui.txt` and `QuestionGuide.aui.txt` are generic tween-only sample templates.
