# Development workflow

The repository is the canonical source for all tracks. Work from current main. Pull before editing and again before integrating; preserve unrelated changes. Commit finished work, push to main and verify the remote commit. Do not maintain separate full-package ZIP histories or overwrite another track's changes.

- Native layout and Unity editor track: own native controls, layout, importer usability, runtime integration and sample validation.
- Presentation track: own layered skins, state/motion/lifecycle, Animator/VRCTween/LitMotion backends and presentation examples.
- Shared compiler, schema, importer and hierarchy writer changes require integration with both tracks' existing features. Coordinate before large changes; keep changes focused.
- AUI remains the authoring foundation; native uGUI is the output. Preserve original functionality and upstream attributions. Use optional SDK-specific integration, not a mandatory SDK dependency.
- The .aui asset is imported directly as a GameObject. No generated prefab sidecars or scene references in importer assets.
- Keep source, docs and examples human-maintainable. Use normal Unity metadata and package manifests. Never include private conversations, personal hardware, credentials or local personal paths in repository content or commit messages.
- Update the appropriate source attribution map for changed and added files. Keep versions in package manifests. Test actual import and interactions where available; distinguish static checks from Unity execution.

Procedural styling track: owns SdfPanel.shader, AuiSdfStyle, SdfPanelMaterials and procedural samples. Coordinate cascade/importer/runtime changes with existing native and presentation tracks; do not introduce a parallel state machine.

Managed runtime track: the canonical AUI algorithms remain in com.declarative.ugui.vrchat/Runtime. Do not edit the generated managed projection by hand. When changing the canonical runtime or its projected tests, run node com.declarative.ugui.managed/Tools~/sync-runtime.mjs and its --check mode, and retain attribution. Platform adapters live in the managed package. The existing ScriptedImporter now selects the managed or VRChat runtime. Project editor builder changes and shared resources with the same sync script. Keep the platform seams in Tools~/project-editor.mjs and never add a second importer. Do not declare managed import parity until Unity compilation, rendering and interactions are qualified.

Presentation scope: develop general-purpose features and independently authored, runnable examples. External visual or interaction references are private research inputs, not package features or deliverables. Keep reference-specific extractors, reconstructed interfaces, third-party data, artwork, text and comparison projects outside Git. Public documentation and tests describe generic capabilities, not the reference sources. Preserve useful generic code and original example assets.
