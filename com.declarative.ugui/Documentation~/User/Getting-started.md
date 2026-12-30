# Getting started

## Install

The base package targets Unity 2022.3 and uses uGUI and TextMeshPro. It does not need VRChat, UdonSharp or Horizon GUI installed.

In Package Manager choose **Add package from git URL**:

```
https://github.com/s-ilent/declarative-ugui.git?path=/com.declarative.ugui
```

Alternatively, use **Add package from disk** with the package's `package.json`, or embed the package directory under your project's `Packages/` folder. Import TMP Essential Resources through **Window → TextMeshPro** if needed. Do not install upstream AUI alongside Declarative uGUI; they share the same source extensions and core assembly.

If you need runtime data bindings, add the [VRChat](../../../com.declarative.ugui.vrchat/README.md) or [managed](../../../com.declarative.ugui.managed/README.md) integration as described in [Controls and interaction](Interaction.md). The default authoring workflow below needs neither.

## Try an existing interface

In Package Manager, select Declarative uGUI, open **Samples** and import **Native UI examples**.

- `AudioBrowser.aui`: a scrollable list and responsive layout.
- `NativeHud.aui`: nested interface regions.
- `SettingsPanel.aui`: text fields and dropdowns.
- `MonitorPanel.aui`: native sliders, toggles and layered content.
- `BakedCard.aui`: fixed imported layout.

Drag an `.aui` from the Project window into the scene. Unity imports the file itself as a GameObject prefab, without creating a separate prefab next to the markup.

## Create a view

Create a text file called `Hello.aui` in `Assets/UI/`. Use this source:

```xml
<view name="Hello" id="root" width="420" height="160">
  <style>
    view { padding: 16; gap: 12; background: #263748; }
    .title { font-size: 24; color: #ffffff; }
    .row { flex-direction: row; gap: 8; align: center; }
    .action { width: 100; height: 36; background: #446F81; }
  </style>
  <text id="title" class="title">Hello, Unity!</text>
  <panel id="actions" class="row">
    <text id="status" style="grow: 1">Ready</text>
    <button id="confirm" class="action">OK</button>
  </panel>
</view>
```

Save the file and let Unity import it. Select the asset in the Project window to see its import settings and any diagnostics.

The root `width` and `height` describe the initial layout dimensions, not metres in the scene. By default, the root stacks the title above the row. Inside that row, the status label takes the remaining space and the button keeps its preferred width. Move elements in the markup to change their order.

## Place it in your scene

Select the source asset in the Project window and choose an output mode in its Inspector:

- **World Canvas** (default): creates a placement root containing a world-space Canvas, with CanvasScaler and GraphicRaycaster. Set its world scale in the importer and place the root like any object. Resize the generated Canvas child to check how the native layout adjusts.
- **Component**: imports a RectTransform hierarchy without a Canvas. Drag it beneath your existing Canvas, or select a Canvas and use **Tools → Declarative uGUI → Scene authoring → Place component instance**.

Click **Apply** after changing importer settings. Changing output mode can invalidate scene references, so decide before wiring a view into a scene.

For native controls, use the scene's EventSystem and appropriate input module. For VRChat world UI, configure the SDK's UI shape and collider as usual. The importer does not infer the interaction surface from the scene.

## Update the interface

Edit the markup and save. Stylesheets and referenced assets are import dependencies. Keep the `.aui`, its `.meta`, stylesheets and source assets in version control. The import settings are part of that metadata.

Treat the imported prefab like an imported model: edit the source instead of its generated children. Set up gameplay events and references on a scene instance or a separate wrapper prefab. Keep element IDs stable to preserve compatible overrides where possible. Unity controls imported object IDs, so structural edits may invalidate references.

If a change fails to import, read the Inspector's diagnostic and correct the indicated source line. If the source is malformed, the importer may not retain the last successfully imported result.

## Updating the package

Use matching releases of all installed Declarative uGUI packages (currently 0.4.1). When installing from Git, pin each package to the same commit after the package path (for example, `?path=/com.declarative.ugui#<commit-sha>` with the actual commit SHA in place of the placeholder). Update optional packages together with the base package; do not mix old generated sample controllers with new imported samples. Embedded packages are copies in your project that do not automatically update when the repository version changes. Update those copies yourself. Unity copies imported samples into version-specific Assets folders. If you want a new sample version, back up your edits first and avoid importing duplicate copies with the same asset GUIDs.

Next: [Authoring interfaces](Authoring.md).
