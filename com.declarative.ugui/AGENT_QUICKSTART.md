# Runtime baseline

Read the original AUI docs in Documentation~ and UPSTREAM-PARITY.md first. Do not reimplement existing upstream behavior. For a VRChat runtime view install the optional package, set AUI Runtime in the importer, then prepare source/programs. Use the original solver for advanced layout. The native hybrid is restricted and diagnoses conflicts. Keep imported `.aui` as the only prefab output. The static authoring workflow below still applies without the runtime.

# Agent quickstart

- Author `.aui` and `.auis` under `Assets/`, not prefab YAML. Keep explicit IDs stable. Use `AudioBrowser.aui` and `NativeHud.aui` in `Samples~/Native` as real examples.
- Edit order by moving markup nodes, never by reconstructing the prefab; use `grow: 1` for a flexible region and `width`/`height` on fixed controls. Reuse shared styles and inline components. Check `README.md` for native limitations and `keep` ownership groups.
- The `.aui` is the prefab asset. Save markup/stylesheets and allow Unity to reimport; call `PrefabAuthoring.Reimport(path)` for an explicit synchronous reimport. Set World Canvas (default) or Component in the importer Inspector. Drag the source asset into the scene; for Component select the target Canvas in the Hierarchy and use Tools → Declarative uGUI → Scene authoring (or drag beneath the Canvas). The importer Inspector has no scene references. Keep the `.aui.meta` with source because it stores import settings. Do not generate or check in prefab sidecars. Resize the Canvas child for native layouts; baked layouts retain fixed dimensions.
- Typography: set importer default TMP font or use inherited `font-family` with a path or named `@font-face`. See README for weight/style/material and spacing semantics. No font files are supplied.
- To inspect the actual generated structure, open the prefab or place it on a Canvas. Do not change reserved generated names. Use ordinary UnityEvents and project-specific scripts. For VRChat `WorldTools` writes the existing UdonBehaviour's `SendCustomEvent` persistent listener without a new runtime type.
- Core code: `Core/AuiCompiler.cs` → `Core/Resolve/NativeAuthoring.cs` → `Editor/HierarchyWriter.cs`. Native group configuration is `Editor/HorizonLayout.cs`. `Editor/ViewImporter.cs` imports the actual GameObject; `Editor/Typography.cs` resolves font assets and applies TMP properties. `Editor/PrefabAuthoring.cs` retains the direct scene workflow and styled baked metrics. The standalone wrapper is built in `Editor/WorldPrefabAuthoring.cs`.
- Headless source diagnostics without Unity (requires .NET SDK 8):

```sh
dotnet run --project Tools~/compiler-cli/DuiCompiler.csproj -- Samples~/Native/AudioBrowser.aui Samples~/Native/NativeHud.aui Samples~/Native/BakedCard.aui Samples~/Native/MonitorPanel.aui
```

This compiles the reused AUI Core and prints the resolved tree, diagnostics and baked rectangles, not actual Unity assets. For language server development, `dotnet build Tools~/aui-lsp/AuiLsp.csproj`; optionally use the upstream VS Code extension build in `Tools~/vscode-aui` (Node 18+, .NET 8, NuGet/npm access). Its old AUI completion/quick-fix suggestions are not all supported by this profile; authoring diagnostics use the new mode. Do not install both extension variants together.

For real Unity tests, add `"testables": ["com.declarative.ugui"]` to the project `Packages/manifest.json` (merge with existing testables), install Unity Test Framework if not present, and import TMP Essential Resources. Run EditMode tests in assembly `Declarative.UGUI.Tests`, especially `NativeCompilerTests`, `RegenerationTests`, and `SampleTests`. In batch:

```sh
Unity -batchmode -projectPath /path/to/project -runTests -testPlatform EditMode -assemblyNames Declarative.UGUI.Tests -testResults results.xml -logFile unity-tests.log
Unity -batchmode -projectPath /path/to/project -executeMethod DeclarativeUGUI.Editor.PrefabAuthoring.BuildAllBatch -quit -logFile unity-build.log
```

Use the actual path to your licensed Unity 2022.3 executable. Import the sample into Assets first for BuildAllBatch. Test on an ordinary project first, then on a VRChat world project (UI interactions/Udon events are separate). Record Unity version, logs, test results and prefab fileID checks before calling the milestone qualified.

## Presentation benchmark

Import `Samples~/Presentation/BasicGuide.aui` (Package Manager → Layered presentation guide), see `Documentation~/PML-BENCHMARK.md`. Use upstream `anchor`/`position: absolute` for layered artwork inside flow containers, `clip` for masks, child composition inside buttons, `:hover`/`:pressed`/`:selected`/`:disabled` for native background skins. The local reference generator in `Tools~/pml-reference` uses the provided PlayOnline ZIPs without distributing their assets. Do not claim visual parity without viewing an actual Unity render.

## Native Animator presentation

Use `animate="true"` on a button, `state-owner="button"` on its decorative targets, upstream `:hover`/`:pressed`/`:selected`/`:disabled` rules and one owner `transition: all 120ms linear`. For image loops use `frames="a.png;b.png" frame-rate="5"` and optionally `frame-state="hover"`. See `Samples~/Presentation/MotionGuide.aui` and `MotionGuide.auis`. No generated files beside source: `TweenMotionBaker` selects the backend; Animator delegates to `NativeMotionBaker` for controller/clip graph subassets. Do not enable the optional AUI Runtime or apply direct editable scene generation for this path. Run the new imported graph/clip and Selectable event tests; actual Unity validation is outstanding.

## Lifecycle motion and optional engines

Use `ArrivalGuide.aui` and `ArrivalGuide.auis` as the first benchmark. `NativeLifecycle` resolves durations/eases and per-parent child stagger; `LifecycleBaker` builds a shared plan and either imports one Animator or delegates to the installed VRCTween/LitMotion adapter via `ViewLifecycleBackend`. `presentationBackend` is importer metadata, not the root layout backend. Leave `auiRuntime` off. Do not attach per-control MonoBehaviour/Update loops or emit generated prefab/animation/program source sidecars. The optional VRChat package ships two Udon program assets (lifecycle and state motion); compile through the Inspector, outside asset import. `ViewTweenMotionBackend` consumes the flattened shared state plan. The tween state driver uses one native-state scan per frame, not per-button Update loops or Animators. `InteractiveGuide.aui` combines the two plans. Read `Documentation~/PRESENTATION-BACKENDS.md` for the performance comparison. No actual timing comparison is claimed without profiling.
