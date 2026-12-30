# Integration implementation notes

Historical engineering notes; see the package README for current setup. Verify current source before relying on prior limitations or qualification statements.

# Declarative uGUI — LitMotion presentation adapter

Optional package for ordinary Unity 2022.3+ projects, not VRChat. Install `com.declarative.ugui` at the matching release version (see this package's manifest) and AnnulusGames LitMotion 2.0.2 before embedding this package. LitMotion is not redistributed here. Add its pinned Git URL to the Unity project `Packages/manifest.json` dependencies (or install via OpenUPM):

```json
"com.annulusgames.lit-motion": "https://github.com/annulusgames/LitMotion.git?path=src/LitMotion/Assets/LitMotion#v2.0.2"
```

The LitMotion package supplies Burst, Collections and Mathematics dependency requirements. Install the adapter as an embedded UPM package, not inside Assets. In the imported `.aui` Inspector, turn AUI Runtime off and select **Presentation backend → LitMotion**; Apply. Test the base package's `ArrivalGuide.aui` sample. A single `AuiLitPresentation` component owns the view's enter/exit schedule and binds actual `LMotion.Create` motions to CanvasGroup alpha and local scale. It cancels outstanding handles on disable and supports reversing while an exit is in progress. It has no Update function and uses LitMotion's normal scaled-time scheduler. Reopen by calling `Enter`; exit by `Exit`. `animate="true"` controls and sprite sequences use one additional `AuiLitStateMotion` per view, with no Animator. It observes native Selectable states via invisible signal Images and dispatches interruptible LitMotion tweens only when the state changes. Discrete sprite frames are scheduled from elapsed scaled time. This driver has one LateUpdate scan per view; benchmark rather than assume a speedup. Test `MotionGuide.aui` for state motion and `InteractiveGuide.aui` for combined presentation.

Tests: add this package to `testables` in your project manifest. Run the Editor import test and Runtime/PlayMode `DelayExitReverseAndDisable` and `NativeInputInterruptsTweensAndFramesRestore`; TMP Essential Resources are required. The adapter and tests have not been compiled or played here. API references: https://annulusgames.github.io/LitMotion/articles/en/binding.html and https://annulusgames.github.io/LitMotion/articles/en/motion-control.html . All new adapter source is MPL-2.0; the external LitMotion dependency has its own MIT license.
