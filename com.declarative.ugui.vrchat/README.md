# Declarative uGUI for VRChat

Use this optional integration for the original AUI runtime and VRCTween presentation in a VRChat world. To import ordinary uGUI controls you only need the base package.

## Install and prepare

Install the [base package](../com.declarative.ugui/README.md) and a matching VRChat package in a Unity 2022.3 Worlds project with Worlds SDK 3.10.4+ and UdonSharp. The package manifest lists Vector Graphics as a dependency. Install through Package Manager from the same repository commit (or embed the matching directories):

```
https://github.com/s-ilent/declarative-ugui.git?path=/com.declarative.ugui.vrchat
```

Select a view in the Project window and enable **AUI Runtime**. Choose VRChat as Runtime integration and set the output mode to World Canvas or Component. Click Apply, then **Prepare AUI runtime**, and wait for script compilation. Place the imported `.aui` asset in the scene and configure the VRChat UI shape, collider and interaction as appropriate. Unity needs the generated controller source and Udon program for compilation; the imported asset is still the prefab.

Import **Demo** from Package Manager and follow the [sample setup](Samples~/Demo/README.md). Use the original dynamic layout solver unless the view specifically needs the restricted native hybrid. Edit your own controller partial class and leave the generated file untouched. If preparation reports a stale program, finish compilation and prepare again if needed.

For the **VRCTween** presentation backend on a standard native imported view, leave AUI Runtime off and select VRCTween in the Presentation backend Inspector. Prepare its runtime programs when prompted; an embedded package may be necessary if Unity cannot write program assets into a read-only cache.

See the [user guide](../com.declarative.ugui/Documentation~/User/README.md), particularly [controls and interaction](../com.declarative.ugui/Documentation~/User/Interaction.md) and [presentation](../com.declarative.ugui/Documentation~/User/Presentation.md). Test your view in ClientSim and a real VRChat client, even if it imports successfully.

## Reference

[Developer integration notes](Documentation~/Developer/Integration-notes.md) · [Original upstream AUI docs](Documentation~/Upstream/README.md) · [Third-party notices](THIRD_PARTY_NOTICES.md). The upstream documentation describes AUI's original setup, not the current imported-asset workflow.
