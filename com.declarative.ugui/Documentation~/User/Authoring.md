# Authoring interfaces

## Structure first, styling second

A view is a tree of elements. The layout follows the order of children in the source unless you explicitly position them outside the flow. Give each generated element a stable ID and use classes to share styles. AUI uses a subset of HTML- and CSS-like syntax; it does not implement a browser's full layout engine.

To share a stylesheet between views, put `Common.auis` beside them and reference it with `<link href="Common.auis"/>`. The importer also recognises a stylesheet with the same base filename as a view. Styles can be inline, in a `<style>` block, or in a linked sheet. Tag selectors, classes, state selectors, variables and inline styles are supported; descendant CSS selectors are not.

```css
view { padding: 16; gap: 10; align: stretch; }
.row { flex-direction: row; align: center; gap: 8; }
.label { width: 140; }
.field { grow: 1; min-width: 100; shrink: 1; }
```

## Flow layout

| Style | Purpose |
| --- | --- |
| `flex-direction: row` | Place children horizontally; the default is a column. |
| `gap: 8` | Space between siblings. |
| `padding: 8 12` | Inner spacing (vertical, horizontal). |
| `margin: 4 0` | Outer spacing around an element. |
| `align: stretch` | Fill the available cross-axis space. |
| `justify: center` | Centre content along the main axis. `space-between` distributes free space. |
| `width: 120; height: 36` | Preferred element dimensions. |
| `grow: 1` | Share surplus main-axis space with other growing children. |
| `shrink: 1; min-width: 80` | Allow compression without going below a minimum width. |

Automatic sizing can use the size Unity or TextMeshPro calculates for the content. Native layouts support percentages and margins within limits; percentage sizes need a parent with a calculable dimension. Use cells of the same outer size for responsive grids and fixed-size panels for wrapping elements of different sizes. The package does not promise general CSS sizing or every combination of nested flex layouts. The importer reports unsupported constraints in its diagnostics. Resize the generated Canvas to check how your layout behaves.

### Responsive rows and stacks

Use `stack-below="360"` on an ordinary row in a native AUI runtime view to switch its direction when the **panel's own width** is below 360 layout units. The panel must be auto-sized in a column with `align: stretch`. Its children keep their identity, binding values and listeners as the layout changes.

```xml
<panel id="levelRow" stack-below="360"
    style="flex-direction: row; align: start; gap: 10">
  <text id="levelLabel" style="grow: 1">Output level</text>
  <slider id="level" bind="{level}" style="width: 190; height: 36"/>
</panel>
```

Above the breakpoint, `grow` distributes the spare row width. Below it, children appear in source order, auto widths stretch, fixed widths remain fixed, and native layout measures the combined height. At exactly the breakpoint the row is horizontal. Choose a breakpoint large enough for the row's preferred widths and a narrow layout wide enough for any fixed-width controls. Keep the panel and direct children free of margins, percentage dimensions, maximum sizes, shrink, overlays and independent layout motion; use padding inside child panels instead. Stacks cannot be nested, repeated or pooled. This feature uses the existing AUI runtime, not the SDK-free authoring backend. See the volume and status-input rows of the runtime mixer demos.

### Width-fitted runtime grids

In a native AUI runtime view, opt into `grid-fit="true"` on a uniform wrapping panel. Its fixed cell width becomes the desired minimum width; the fixed cell height stays unchanged. The grid selects as many columns as fit, then expands their widths equally to occupy the available content width. At narrow widths it becomes a single column, without recreating any controls.

```xml
<panel id="actions" grid-fit="true"
    style="flex-direction: row; wrap: true; align: start; gap: 8; padding: 4">
  <button id="all" style="width: 140; height: 40">All</button>
  <button id="recent" style="width: 140; height: 40">Recent</button>
</panel>
```

Place this panel in a column with `align: stretch` and an allocated width, leaving the panel's own width and height automatic. The grid's preferred height follows its row count. At widths below the desired minimum, the single column compresses to the available space. Cell widths include no margins; use padding inside each cell. A fitted grid cannot be repeated, pooled or nested inside another fitted grid. Ordinary fixed-cell wrapping still works without an AUI runtime. See the filter controls in NativeLibraryDemo and ManagedLibraryDemo.

Set `backend="baked"` for a fixed-size view. The original AUI solver generates fixed RectTransforms. Some interactive or scroll controls are available only in native mode. For advanced dynamic layouts and bound values, use the optional runtime with its original solver.

## Elements

| Element | What it creates |
| --- | --- |
| `view`, `panel`, `div` | Root or container |
| `text` | TextMeshPro label |
| `button`, `toggle`, `slider`, `input`, `select`, `progress` | Native controls and indicators |
| `tabs` and `pages` | Page selection and content |
| `scroll` | ScrollRect with a masked viewport |
| `image`, `rawimage`, `icon` | Sprite, texture or procedural icon where supported |
| `prefab` | Existing RectTransform prefab or imported component |
| `spacer` | Fixed or flexible space |

A scroll region needs a defined or flexible viewport height. Use `scrollbar="auto"` for the ordinary auto-hiding scrollbar. Open the sample browser for a complete scroll layout. The runtime also supports repeated elements, list controls and pagination.

For reusable UI, make shared .auis classes, inline components with explicit template IDs, or component-mode .aui assets referenced through `<prefab id="toolbar" src="Toolbar.aui"/>`. The native importer incorporates the referenced prefab into the generated view. Do not assume it remains a live nested prefab instance. Direct scene authoring can use linked instances.

In a native AUI runtime view, a referenced component normally has its declared preview size. Set an instance width or height explicitly to `auto` when you want the parent layout to measure its live content instead. For example, `NativeAudioRack.aui` in the VRChat demo lets each channel strip grow in height when its labels wrap. The child must use native layout and `show: none` or `show: fade`. This is not available for baked children, pooled/repeated owners or grid and percentage-partition cells.

## Text and fonts

Use literal text inside a label or button. Set `wrap="true"` on long labels and let their height grow; `ellipsis="true"` is available when truncation is intentional. Use a project TMP font asset, not the raw TTF or OTF file. Set a default in the importer or choose a face in a shared stylesheet.

```css
@font-face {
  font-family: Interface;
  src: url("Assets/Fonts/Interface Regular SDF.asset");
  font-weight: 400;
}
view { font-family: Interface; font-size: 18; }
.heading { font-size: 26; font-weight: 700; }
.caption { color: #B9D7EC; }
```

Replace the path with your own font asset. Register actual bold and italic faces if you need them. Use `font-asset` on a label to override the family. `font-material` selects a compatible TMP material preset. Rich labels support TMP markup when escaped as XML text, for example:

```xml
<text id="hint" rich="true" wrap="true">&lt;b&gt;Tip:&lt;/b&gt; resize this panel.</text>
```

Font fallback, glyph coverage and line breaking depend on the project's TMP configuration. The optional AUI runtime has additional localization and font baking workflows.

## Images and graphics

Asset paths resolve relative to the source or as exact `Assets/...` or `Packages/...` paths. An `image` references a Sprite; a `rawimage` references a Texture or RenderTexture. For example:

```xml
<image id="cover" src="Artwork/Cover.png" style="width: 96; height: 96" mode="fit"/>
```

Use `background: #263748` for flat panel fills, `background: sprite(Card.png)` for a sprite background or `material="Assets/UI/Card.mat"` for compatible custom material assets. For rounded corners, gradients and shadows without background textures, see [Presentation](Presentation.md).

For decorative layers outside the layout flow, use `anchor: fill` or absolute positioning and insets where supported. Use flow layout for the main interface and absolute positioning for overlays. `clip="true"` applies rectangular clipping on supported containers. Procedural rounded corners do not change the clipping or hit region.

## Common issues

- **Elements overlap:** check whether the importer can calculate the sizes of parents and children. Use grow/shrink and min sizes before reaching for absolute positions.
- **Blank or truncated labels:** check the font asset, glyph coverage, wrapping, width, height and diagnostics. Let labels size themselves vertically where possible.
- **A source fails to import:** check IDs, XML structure, exact asset paths and supported style declarations. Check the importer diagnostics. There is no generic browser CSS fallback.
- **Scene references break on reimport:** keep the ID and element type stable, and keep authored wiring in scene instances or wrapper prefabs.

Next: [Controls and interaction](Interaction.md).

### Scoped inline presentation components

Give every repeated inline component instance an explicit, unique `id`. The compiler scopes its authored child IDs and presentation references together before resolving the view. For example:

```xml
<component name="LibraryPane">
  <prop name="caption"/>
  <panel style="align: stretch; height: 180">
    <tabs id="nav" for="sections" style="height: 32">
      <tab id="browseTab" page="browse">{caption}</tab>
      <tab id="detailTab" page="detail">Details</tab>
    </tabs>
    <pages id="sections" default="browse" style="grow: 1">
      <page id="browse"><text id="browseCopy">Browse</text></page>
      <page id="detail"><text id="detailCopy">Details</text></page>
    </pages>
  </panel>
</component>
<LibraryPane id="albums" caption="Albums"/>
<LibraryPane id="radio" caption="Radio"/>
```

The first instance's navigation refers to `albums_sections` and `albums_browse`; the second uses `radio_sections` and `radio_browse`. The same scoping applies to page links/history, focus hints, modal open/close, contextual modal text ID lists, disclosure and notices. Page-select option values are scoped only for the select named by a local page group. Ordinary select values, text, classes, handler names and typed bindings are not rewritten. References that do not match local IDs remain external. An authored root ID is an alias for the instance ID (not a second generated element).

To forward an outer local ID to a nested inline component's string prop, pass `@localId` at that nested usage. For example `<Dismiss id="done" target="@dialog"/>` passes the enclosing component's scoped dialog ID, which the nested template can use as `close-modal="{target}"`. Use globally unique instance IDs when linking from outside. Anonymous instances retain their previous unscoped behavior.

For typed views, pass each instance its own host binding rather than sharing a fixed property name in the template: `<Confirmation id="albumDialog" visible="{albumOpen}" caption="{albumTitle}"/>` and `<Confirmation id="stationDialog" visible="{stationOpen}" caption="{stationTitle}"/>` can both use `enabled="{visible}"` and `<text>{caption}</text>` inside their template. The expanded controller keeps the independent bool and string properties. A string prop can also supply a host handler name. A select inside a component can take a literal capacity via a prop (`max="{capacity}"`); its runtime option slots are reserved separately for each instance after expansion. Inline templates may nest up to eight levels.

This is compile-time expansion shared by both runtime targets and the SDK-free importer; it does not change the feature support of a particular presentation backend. For example native notices and editor-only overlay actions still require their existing native presentation profile.

### Feathered dialogue backgrounds

Use `background: rgba(0,0,0,.85); border-radius: 18; background-feather: 24 80 36 44;` on a panel. Four distances specify top, right, bottom and left; two values specify vertical and horizontal distances. The feather expands only the rendered decoration, not content layout or hit area. Solid fill remains uniformly dark inside and fades outside to transparent. Inset borders retain independent alpha. See `FeatheredBackdrop.aui` and the [procedural styling guide](../PROCEDURAL-STYLE.md#feathered-solid-backdrops). Geometry and fill are bake-only; fade the containing group instead of binding background color.
