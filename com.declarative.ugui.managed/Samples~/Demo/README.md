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


## Signal listening desk — integrated multimedia sample

Prepare and drag `ManagedSignalDeskDemo.aui` into a scene. This is an original local music interface with procedural cover artwork, reusable cover components, three workspace pages, back/forward history, stable repeat-row context, cascading menus, a saved-track filter, animated track disclosure, timed notices, shared transport, and a runtime reduced-motion preference. It needs no network or third-party media.

The default layout is 780 × 580. For a compact listening session, resize the view to approximately 520 × 500: the cover/description and persistent transport change from rows to stacked groups, while each workspace page scrolls independently. The sidebar and playback controls stay available. Resize back to the default width and check that playback, gain, selected page and the same control objects are preserved. These are intended qualification sizes, not a measured minimum viewport guarantee; verify TMP and scrollbar geometry in Unity.

For audible playback, add an AudioSource to the imported instance (or assign a local AudioSource), disable Play On Awake and Loop, and assign it to **Audio Output** on the generated controller. Assign the three included PCM WAV clips from `SignalDeskAudio` to **Audio Tracks** in this exact order: FirstLight, HarbourLines, Afterimage. The importer itself creates no scene references. Without assigned clips, the app clearly labels its mode as a silent preview and runs the same transport timeline. The three short audio sketches are original synthesized test assets released under CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/); the AUI/controller code is MPL-2.0.

Exercise Discover → Library → Now playing → Back/Forward; play, pause, seek, change track and change gain/mute. Move either volume slider and confirm the player and persistent transport stay synchronized. In Library, open More on each row, open More options, save/remove a favorite and filter Favorites; check the anchor, branch dismissal, typed status and notice expiry. On Now playing, expand/collapse track information and reverse during animation. Toggle Reduce motion and repeat. Resize the native Canvas and check that the sidebar, artwork, text and transport reflow without changing source. All state is local to the view instance; it is not a shared world media player or persistent playlist service.

Unity Play Mode/client rendering and interaction still need qualification; the sample has not been executed in Unity here.
