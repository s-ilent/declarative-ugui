# Declarative uGUI managed runtime

Add this optional runtime to use data binding, dynamic layout and typed AUI controllers in ordinary Unity projects without the VRChat SDK.

Install the [base package](../com.declarative.ugui/README.md), matching managed runtime package, and LitMotion 2.0.2. Ensure TMP Essential Resources are imported. Add the optional package from the matching repository commit, or embed it:

```
https://github.com/s-ilent/declarative-ugui.git?path=/com.declarative.ugui.managed
```

Enable **AUI Runtime** in the `.aui` asset Inspector, select **Managed** under Runtime integration, choose the output mode and click Apply. Click **Prepare AUI runtime**. The importer generates the C# controller and reimports the GameObject when Unity finishes compiling. Use the handwritten controller for application logic. Keep the same target for nested views.

Import **Managed runtime demo** from the Samples tab for the mixer, catalogue, virtual track browser and integrated Signal listening desk examples. See the [sample instructions](Samples~/Demo/README.md). Managed text inputs use a native TMP editor and require the scene's EventSystem/input module. Press Enter or move focus away to accept an edit. Press Escape to cancel. VRChat-specific player attachment and URL input are not supported. Test the target Unity version and features in Play Mode.

See [the controls and interaction guide](../com.declarative.ugui/Documentation~/User/Interaction.md) for the binding workflow. [Developer integration notes](Documentation~/Developer/Integration-notes.md) describe the shared runtime projection and test coverage.
