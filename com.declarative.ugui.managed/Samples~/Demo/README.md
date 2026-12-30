# Managed runtime examples

Install the core and managed packages, LitMotion and TMP Essential Resources. Import this sample into Assets using Package Manager. The .aui importers explicitly select Managed (no VRChat SDK or Udon programs required). The preparation queue writes the generated C# and materializes the author template only if no author file exists. If auto preparation is disabled, select the .aui and click Prepare AUI runtime. The preview button is available before the controller is compiled.

Drag the imported GameObject main asset into a scene, face its Canvas with a camera and add an EventSystem with the input module appropriate for your project. Enter Play Mode.

- ManagedMixerDemo: volume, mute, disabled Ping, variable repeat count and editable status text (maximum 16 characters). Click the status input, type, press Enter to commit to the existing status binding or Escape to cancel.
- ManagedLibraryDemo: six rows paging 1,003 albums, selection, shortlist and empty state.
- ManagedVirtualListDemo: ten rows scrolling 10,003 tracks, jump to first/last and selection.

The original AUI logic and styles are adapted from the VRChat demo, not rewritten. Neither the .aui importer nor the preparation queue creates scene references, generated prefab sidecars or Udon program assets. For localization in your own views, use AUI Managed/Rebuild Language Table explicitly in your scene. The shared managed runtime and these imported fixtures still need Unity compilation and Play Mode qualification.


- ManagedAudioRack / ManagedChannelStrip: two independent instances of a native child component, with responsive gain sliders, mute, meters and typed events. Prepare both, then drag the rack (not the Component-output strip) into a scene. Open AUI Managed/Preview to compare 720 and 480 layout-unit widths without changing source or generated controllers. See the VRChat Demo documentation for the equivalent manual qualification procedure. The sample does not process audio.

### Shared catalogue details dialog

In `ManagedLibraryDemo.aui`, rename an album, then use its **Details** button. The controller receives the current repeat row, resolves the stable data index, populates the three typed detail bindings and then the declarative modal action opens one shared dialog. Close it with Return to catalogue or the scrim, go to another catalogue page, and inspect a different album. Verify that the displayed title, catalogue ID and entry number match the new row; the bound `DetailsVisible` property must return to false after dismissal. This is a local sample with generated catalogue entries and procedural cover art; no audio playback is implied. Check actual Play Mode/client behavior before qualifying this fixture.
