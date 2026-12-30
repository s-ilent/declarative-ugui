# Declarative uGUI

Create Unity uGUI prefabs from XML-like markup and CSS-like styles. Unity imports `.aui` files as GameObject assets, which you can place in scenes like other prefabs.

## User guide

- [Getting started](Documentation~/User/Getting-started.md): install, import a sample, build your first view.
- [Authoring interfaces](Documentation~/User/Authoring.md): layout, styles, typography, assets and reusable UI.
- [Controls and interaction](Documentation~/User/Interaction.md): UnityEvents, typed controllers and runtime setup.
- [Presentation](Documentation~/User/Presentation.md): procedural graphics, control skins, transitions, navigation and overlays.

The base package targets Unity 2022.3 and includes native uGUI and baked layout without the VRChat SDK. Add the [VRChat runtime](../com.declarative.ugui.vrchat) or [managed runtime](../com.declarative.ugui.managed) if you need bindings and dynamic AUI behavior. Install compatible package versions together. See the [repository overview](../README.md) for the four package choices.

## Contribute

The [developer reference](Documentation~/Developer/README.md) contains compiler and importer architecture, upstream source documentation, qualification procedures and implementation history. See [NOTICE](NOTICE.md) and [source attribution](Licenses~/SOURCE-MAP.tsv) for licensing.
