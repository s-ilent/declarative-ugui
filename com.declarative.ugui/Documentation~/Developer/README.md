# Developer reference

This section is for contributors, maintainers, and automation working on the package itself. If you want to build an interface in Unity, start with the [user guide](../User/README.md).

## Architecture

The shared AUI compiler (`Core/AuiCompiler.cs`) parses markup and styles, resolves the cascade, and produces the same document model used by both the native importer and optional runtime. The native authoring profile (`Core/Resolve/NativeAuthoring.cs`) checks which features the selected native/baked layout can express. `Editor/ViewImporter.cs` creates the imported GameObject; `HierarchyWriter.cs`, `HorizonLayout.cs` and `Typography.cs` configure actual Unity objects. `WorldPrefabAuthoring.cs` supplies World Canvas output.

Dynamic AUI behavior is canonical in the VRChat runtime. The managed package projects shared source for ordinary Unity, keeping platform adapters separate. Regenerate that projection with `node com.declarative.ugui.managed/Tools~/sync-runtime.mjs` and run its `--check` mode when changing canonical runtime or shared editor sources. See [AGENTS.md](../../../AGENTS.md) for coordination, release and attribution requirements.

## Technical references

- [Native implementation history](Native-implementation-history.md): the former long package README, retained as engineering history, not current setup instructions.
- [Horizon audit](../HORIZON-AUDIT.md) and [upstream parity](../UPSTREAM-PARITY.md): existing upstream functionality and integration status.
- [Procedural panel styles](../PROCEDURAL-STYLE.md): detailed syntax, shader internals, control part styling, batching and qualification.
- [Presentation backends](../PRESENTATION-BACKENDS.md): animation architecture, navigation, overlays and comparative profiling.
- [Validation](../VALIDATION.md) and [runtime qualification](../RUNTIME-QUALIFICATION.md): tests, historical results and required Unity checks.
- [Original AUI README](../Upstream/README.md), [usage](../Upstream/USAGE.md), [reference](../Upstream/REFERENCE.md) and [Horizon README](../Upstream/Horizon-README.md): preserved upstream documentation and attribution. These describe upstream, not the current package's install and prefab generation workflow.

## Development and validation

Work from the current main, keep unrelated changes, and update the package source maps. Use the native samples and the actual runtime demos for regressions. With .NET SDK 8, the source compiler CLI can validate supported markup without Unity:

```sh
cd com.declarative.ugui
dotnet run --project Tools~/compiler-cli/DuiCompiler.csproj -- Samples~/Native/AudioBrowser.aui Samples~/Native/SettingsPanel.aui
```

This is not a Unity import or runtime test. In a licensed Unity 2022.3 project, import the samples, add the relevant packages to the project's `testables` and run Unity Test Framework Edit Mode/Play Mode suites. Check actual rendering, resizing, interactions, imported object identity and references. Test UdonSharp serialization and real VRChat separately. Do not claim qualification from test source alone.

Use a single coordinated version for all four packages; preserve dependency pins, provenance, and user-owned sample copies. Keep historical validation receipts and implementation discussions here, not in the user README. User-facing docs should explain how to accomplish a task with the current release.
