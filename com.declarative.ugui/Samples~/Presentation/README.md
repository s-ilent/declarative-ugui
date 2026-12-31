# Layered presentation guide

Start with **00 Start Here/PresentationShowcase.aui**. Drag the imported GameObject into a scene with the project's normal EventSystem and enter Play Mode. The default Animator backend needs no optional SDK or tween adapter.

- **01 Feature Guides** — individual runnable examples of procedural styling (including FeatheredBackdrop.aui), page transitions (including NestedNavigation.aui and MasterDetailGuide.aui), modals, tooltips, rich text and state/lifecycle motion. Companion stylesheets stay beside their views.
- **02 Advanced Templates** — optional LitMotion/VRCTween features. The .aui.txt files are deliberately not imported as views. Duplicate the showcase, rename the duplicate to the template's filename without `.txt` (for example `DisclosureGuide.aui`), select the desired installed Presentation backend in the Inspector and apply it, then replace the duplicate's source with the template. Keep the duplicate in a first-level folder beside 03 Resources (for example, 02 Advanced Templates). DisclosureGuide demonstrates native accordions and nested expansion (the advanced template animates height). NoticeGuide demonstrates non-modal notification stacks (the advanced template adds timed dismissal and fades). NavigationHistory demonstrates independent nested back/forward histories. FocusGuide requires LitMotion; the other advanced templates work with either tween adapter.
- **03 Resources** — shared stylesheet and click sound. Sprite Fixtures contains the original image assets for independent sprite tests and compatibility; the procedural guides do not need them.

If updating an older sample copy, back up personal edits, remove the old copied sample folder and import the sample again through Package Manager. Do not merge old flat copies with the new layout; that can duplicate Unity asset GUIDs. Existing source and asset metadata were preserved when moving files.

See the package Documentation~/PRESENTATION-BACKENDS.md for individual feature descriptions and qualification steps.

FeatheredBackdrop.aui uses an original bright waterfront scene with compact dialogue and a broad notification using asymmetric procedural SDF feathering. No gradient textures or runtime scripts are required.
