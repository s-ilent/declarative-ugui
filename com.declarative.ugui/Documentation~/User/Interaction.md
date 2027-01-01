# Controls and interaction

The base package creates ordinary uGUI controls. Add the optional AUI runtime if you need generated typed bindings, dynamic layout, repeated lists or data-driven state.

## Native controls (no runtime package)

Specify initial values in markup and use Unity's Inspector events or standard C# APIs in your own scripts. For example:

```xml
<panel id="volumeRow" style="flex-direction: row; align: center; gap: 12; height: 42">
  <text id="volumeLabel" style="width: 120">Volume</text>
  <slider id="volume" min="0" max="100" value="60" step="1"
          style="grow: 1; height: 32"/>
</panel>
<toggle id="mute" checked="false">Mute</toggle>
<input id="preset" placeholder="Preset name" maxlength="32" style="height: 38"/>
<select id="output" value="1" style="height: 38">
  <option id="mono">Mono</option>
  <option id="stereo">Stereo</option>
</select>
```

Wire the generated controls from a scene instance or a wrapper. A Button has `onClick`, a Slider has `onValueChanged`, and the other controls expose their ordinary Unity events. Implement your application logic in your own scripts. In VRChat the native Button can use a scene UdonBehaviour's `SendCustomEvent`; use **Tools → Declarative uGUI → VRChat world tools** where appropriate.

In the native authoring profile, set initial values directly. To use `bind` or typed AUI handlers, enable AUI Runtime. Leave it off when selecting the separate native Animator, VRCTween or LitMotion presentation backend.

## Choose a runtime

| | VRChat AUI Runtime | Managed AUI Runtime |
| --- | --- | --- |
| Target | VRChat world | Ordinary Unity application |
| Controller | Generated UdonSharp partial class | Generated managed C# partial class |
| Dependencies | Worlds SDK 3.10.4+, UdonSharp, Vector Graphics | LitMotion 2.0.2, Vector Graphics, TMP/uGUI |
| Supports | Bound native controls, original AUI solver, localization, state and dynamic content | Shared AUI controller/layout mechanisms; no VRChat player attachment or URL input |
| Setup | [VRChat package](../../../com.declarative.ugui.vrchat/README.md) | [Managed package](../../../com.declarative.ugui.managed/README.md) |

Install the base and matching optional package. Select your `.aui` asset in Unity, enable **AUI Runtime**, select **Runtime integration** (VRChat or Managed), choose the output mode and click Apply. Click **Prepare AUI runtime**. Let Unity finish script compilation and reimport. Compilation uses the generated C# and, for VRChat, the Udon program. The `.aui` remains the prefab.

Use the same runtime target for nested views. The original AUI solver, used by default, is dynamic even when the markup backend is called `baked`. The native runtime hybrid supports fewer layout features. The Inspector reports unsupported combinations rather than silently changing the view.

## Bind values and handlers

With the relevant runtime enabled, a view can express state directly:

```xml
<view name="VolumePanel" id="root" width="360" height="160">
  <text id="title">Output volume</text>
  <slider id="volume" bind="{volume}" min="0" max="100" step="1"
          onchange="VolumeChanged" style="height: 36"/>
  <toggle id="mute" bind="{mute}" onchange="MuteChanged">Mute</toggle>
  <text id="note" if="{mute}">Muted</text>
</view>
```

Preparation generates the controller bindings and handler scaffold. Implement the handlers in your own partial class, leaving the generated `.g.cs` untouched. Use the generated namespace and method signatures. When your application sets a bound property on the controller, the runtime refreshes the elements that use it.

For runnable examples, import **Demo** from the VRChat package or **Managed runtime demo** from the managed package. The VRChat `NativeRuntimeDemo.aui` illustrates bound sliders, toggles, conditionals and repeated rows; the managed examples show mixer and library interactions. Bundled controller examples may need preparation before they run.

### Refreshing lists and choices

Keep your data and stable record IDs in the controller, not in the physical row GameObjects. `SetRepeatCount`, `SetRepeatPage` and `SetVirtualRepeatCount` reuse authored slots; generated item setters populate them. Unchanged count/page refreshes preserve the existing row and do not force a baked layout solve just because the count setter was called.

If sorting, filtering or replacing data changes the identity of a slot without changing the page index, call `InvalidateRepeatRows(repeat, firstSlot, count)` **before** rebinding that range. It retires hover/press state, contextual popup anchors and pending text edits, but does not clear selection or bindings. You still own selection and must set each slot's values for its new record. Page/virtual-window remapping and shrinking the visible count already retire affected slots automatically.

For example:

```csharp
// Slot 2 now represents a different record.
InvalidateRepeatRows(repeat, 2, 1);
SetTracksTitle(2, newTitle);
SetTracksState(2, newState);
```

For dynamically populated dropdowns, set the reserved option labels with `SetSelectOptionLabel`, then use `SetSelectOptionCount` to expose the required rows and `SetSelect` to choose an index. Label edits update the selected header when appropriate; they do not fire onchange or change selection. A count change may clamp the selection silently. Empty lists and empty selects keep their existing behavior.

For localization, create AUI settings, install your runtime's language service, then define translation keys and JSON values. The original AUI runtime supports translation keys, placeholders, language switching and its own font baking workflow. Follow the sample package's setup. Use the [original AUI usage recipes](../Upstream/USAGE.md) for language, binding and repeat syntax, but prepare the views using the current workflow above.

## Troubleshooting preparation

- Verify all installed first-party packages are the same release and that the chosen runtime's dependencies are installed.
- If compilation is in progress, let it finish. Reopen or prepare the view if it still reports a stale program (DUI303). Do not continually regenerate source or edit generated controllers to work around a compilation error.
- Keep your handwritten controller when updating source. Change the integration target only if you also adapt the authored namespace and platform-specific code.
- For VRChat, run the available **AUI → Validate Selected Runtime Prefabs** check, then exercise the UI in ClientSim and the actual VRChat client. For ordinary Unity, test in Play Mode. A successful markup import alone does not verify controller behavior.

Next: [Presentation](Presentation.md).
