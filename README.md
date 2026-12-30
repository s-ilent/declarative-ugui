# Declarative uGUI

Structured, document-style UI authoring for Unity's GameObject-based UI system. Interfaces are authored in markup and stylesheets and imported directly as Unity prefabs. 

Designed for VRchat worlds, but regular Unity is supported as well. 

Built on [AUI](https://github.com/TheArmagan/AUI) and [Horizon GUI](https://github.com/Ibirtem/Horizon-GUI).

## Packages

| Package | Purpose |
| --- | --- |
| [Declarative uGUI](com.declarative.ugui) | Native layout, static baked layout, ScriptedImporter, presentation and authoring tools |
| [VRChat integration](com.declarative.ugui.vrchat) | Original AUI runtime and optional VRCTween presentation |
| [LitMotion integration](com.declarative.ugui.litmotion) | Optional LitMotion presentation for ordinary Unity |
| [Managed AUI runtime foundation](com.declarative.ugui.managed) | SDK-independent runtime, controller generation and .aui import integration (Unity qualification pending) |

Install the base package through Unity Package Manager using the Git URL:

```
https://github.com/s-ilent/declarative-ugui.git?path=/com.declarative.ugui
```

Install the optional packages separately when needed; their external dependencies are listed in their manifests and documentation. See the [base package documentation](com.declarative.ugui/README.md) for setup and examples.

The current integrated release is 0.3.0. All four packages share a release version; use matching versions when installing optional integrations. Native controls and presentation features from both development tracks are included; the combined tree still requires Unity and VRChat SDK qualification. See [release history](CHANGELOG.md).

## Acknowledgements and licensing

This project builds on [AUI](https://github.com/TheArmagan/AUI) by TheArmagan and adapts native layout and UI factory functionality from [Horizon GUI](https://github.com/Ibirtem/Horizon-GUI) by Ibirtem. It retains their source and notices. See the [upstream notice](com.declarative.ugui/NOTICE.md), [source map](com.declarative.ugui/Licenses~/SOURCE-MAP.tsv), and package-specific license files. The project includes MPL-2.0 and Apache-2.0 code; original third-party assets retain their applicable licenses. The presentation examples use original sample artwork.
