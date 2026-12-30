# Declarative uGUI LitMotion presentation

Use this optional package to animate native imported views with LitMotion instead of Unity's built-in Animator. It is for ordinary Unity, not VRChat. You do not need it to author views.

Install the [base package](../com.declarative.ugui/README.md) and LitMotion 2.0.2 before the adapter. Add this Git URL in Package Manager to install the pinned dependency:

```
https://github.com/annulusgames/LitMotion.git?path=src/LitMotion/Assets/LitMotion#v2.0.2
```

Then install the matching Declarative uGUI adapter (or embed the package):

```
https://github.com/s-ilent/declarative-ugui.git?path=/com.declarative.ugui.litmotion
```

Select an imported `.aui` asset. Leave **AUI Runtime** off, choose **Presentation backend → LitMotion** and click Apply. Import the base package's **Layered presentation guide**. Start with the showcase and follow the sample guide for the optional tween templates. Compare animations and interactions in Play Mode. LitMotion's own licence and dependencies apply.

Read the [presentation guide](../com.declarative.ugui/Documentation~/User/Presentation.md) for authoring and [developer integration notes](Documentation~/Developer/Integration-notes.md) for the backend design and tests.
