# Declarative uGUI

Build Unity uGUI interfaces without positioning every RectTransform by hand.

Declarative uGUI uses markup and styles inspired by HTML and CSS. Describe the hierarchy in an `.aui` file and put shared styles in an `.auis` stylesheet. Unity imports the view as a GameObject prefab and reimports it when you edit the source.

Designed for VRChat worlds and ordinary Unity projects, the base package works without the VRChat SDK.

## Get started

1. In Unity 2022.3, open **Window → Package Manager**.
2. Choose **Add package from git URL** and enter:

   ```
   https://github.com/s-ilent/declarative-ugui.git?path=/com.declarative.ugui
   ```

3. Import TMP Essential Resources if your project does not have them.
4. In the package's **Samples** tab, import **Native UI examples**, then drag `AudioBrowser.aui` into your scene. The imported asset is the prefab.

[Read the getting started guide](com.declarative.ugui/Documentation~/User/Getting-started.md) for installation, Canvas options and your first interface.

## What you can build

- Responsive rows, columns and grids; reusable components, shared styles, and native Unity controls.
- Custom typography, sprites, procedural rounded panels, gradients, borders, shadows and control skins.
- Page navigation, dialogs, popups, tooltips and animated presentation.
- Data-bound interfaces with generated, typed controller code through an optional AUI runtime.

## Packages

| Package | When to install it |
| --- | --- |
| [Declarative uGUI](com.declarative.ugui) | Always. Markup, styles, importer, native layout and Animator presentation. |
| [VRChat integration](com.declarative.ugui.vrchat) | VRChat Worlds SDK; typed UdonSharp runtime bindings or VRCTween presentation. |
| [Managed AUI runtime](com.declarative.ugui.managed) | Ordinary Unity; typed managed C# controllers and dynamic AUI behavior. |
| [LitMotion integration](com.declarative.ugui.litmotion) | Ordinary Unity; optional tween-driven presentation for native imported views. |

The current coordinated package version is **0.4.1**. Install matching versions of all four packages you use, preferably from the same repository commit. See [release history](CHANGELOG.md).

The original **Signal listening desk** sample integrates responsive layout, reusable controls, typed navigation, contextual menus, notifications and local audio playback. Try it with the [managed runtime](com.declarative.ugui.managed/Samples~/Demo/README.md) or the [VRChat runtime](com.declarative.ugui.vrchat/Samples~/Demo/README.md). For SDK-free native presentation, import the [Layered presentation guide](com.declarative.ugui/Samples~/Presentation/README.md).

The project is under active development. This release's fresh Unity import, compiled controllers and runtime interactions still require [qualification](com.declarative.ugui/Documentation~/VALIDATION.md#040-qualification-checklist).

## Documentation

**For users:** [User guide](com.declarative.ugui/Documentation~/User/README.md) · [Layout and styling](com.declarative.ugui/Documentation~/User/Authoring.md) · [Controls and runtime](com.declarative.ugui/Documentation~/User/Interaction.md) · [Presentation and procedural graphics](com.declarative.ugui/Documentation~/User/Presentation.md)

**For contributors:** [Developer reference](com.declarative.ugui/Documentation~/Developer/README.md) · [Development workflow](AGENTS.md)

## Acknowledgements and licensing

Built on [AUI](https://github.com/TheArmagan/AUI) by TheArmagan and [Horizon GUI](https://github.com/Ibirtem/Horizon-GUI) by Ibirtem. The original source and notices are preserved. This project includes MPL-2.0 and Apache-2.0 code; third-party assets retain their applicable licenses. See [third-party notices](THIRD_PARTY_NOTICES.md), the [base package notice](com.declarative.ugui/NOTICE.md) and [source attribution map](com.declarative.ugui/Licenses~/SOURCE-MAP.tsv).
