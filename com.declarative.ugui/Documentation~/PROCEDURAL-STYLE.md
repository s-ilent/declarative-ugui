# Procedural panel styling

Procedural decoration is opt-in via `border-radius`, a gradient background, or another procedural property. Legacy `radius`, sprite(), material(), ordinary background colors and sprite border chrome retain their existing paths. Both the base importer and original AUI runtime importer use the same material baker and a built-in Image. No custom runtime component is generated.

## Syntax

```css
.button {
  border-radius: 4 12 8 3;
  corner-curve: cubic;
  background: linear-gradient(180deg, #95825e 0%, #493e30 50%, #17191e 100%);
  border: #cdbb8e;
  border-width: 1.5;
  border2-color: #62553e;
  border2-width: 2;
  box-shadow: inset 0 3 5 #0008, inset 0 -2 4 #0006, 0 4 8 #0008;
  bevel: 0 2 3 #fff6;
  radial-overlay: .2 .2 .8 .6 .3 #fff3;
  shader-properties: float(_ColorAffectInner, .2);
  transition: background .12s linear;
}
.button:hover { background: #ffe8ba; }
.button:pressed { background: #b7a68a; }
```

- Corner radii are 1–4 nonnegative absolute layout units, CSS order TL TR BR BL. Each is constrained to half the shorter dimension. Curves: circular, parabolic or cubic. Legacy radius is the uniform fallback. No CSS elliptical/percentage radii.
- Gradient uses 2–4 color stops, angle in CSS degrees (0 up, 90 right). Implicit stops interpolate evenly between explicit positions (first and last default to 0% and 100%); positions must be strictly increasing. An optional trailing color is a multiplicative tint. Colors interpolate in the project's rendering color space, premultiplied. Use transparent gradient stops for a transparent fill with visible borders. A plain background's alpha is whole-graphic opacity.
- Border is the existing AUI color, with width defaulting to 1. The second band is adjacent to the first. Shadows: X Y blur color, Y down; up to two inset and one exterior. Bevel uses the same syntax without inset. Radial overlay: normalized center X Y (Y down), radii X Y, softness 0–1, color. HSV gradient: degrees, hue/saturation/value shift.
- Geometry, stops and decorations are bake-only. Existing native Selectable/Animator/tween and original AUI runtime animate background tint/opacity rather than individual material uniforms. On a procedural panel a plain state background color tints the existing gradient. Runtime classes do not replace its baked decoration; sprite and material setters deliberately leave its procedural material intact. Unsupported targets and state material changes are diagnosed.
- Custom materials retain the old material() / material attribute route. Editor-only Images/panels can clone an explicit material using `shader-properties: float(_Name, 0.4), color(_Tint, #fff), vector(_Params, 1 2 3 4)`. Shader property type and name are checked; source assets are never mutated. On procedural surfaces, override only independent decoration parameters (_Softness, _ColorAffectInner, _Fill, _HSVShift, _HSVDir, _Radial, _RadialColor, _RadialSoftness). Stencil, clipping, texture and generated geometry properties are reserved. No custom material override on the Udon runtime path yet.

## Geometry and batching

The shader reconstructs quad axes by inverting the screen-space UV Jacobian against interpolated UI mesh positions. The input is a simple, sprite-less Image whose UV0 covers its full quad. No per-size materials, generated backgrounds, auxiliary vertex stream or custom runtime behaviour. Radius/border/blur are mesh/canvas layout units: nested scaling baked into the UI mesh can change apparent thickness. Singular projected quads are discarded. Circular SDF uses distance-space derivatives; alternative curves approximate nearest distance on bounded diagonal curves, with adjacent straight edges included.

One material is shared by identical normalized decoration recipes within the same imported .aui; dimensions and vertex tint are not in the key. Distinct views have separate subassets. Stencil depth creates Unity's normal modified materials. Exterior shadows use one expanded non-raycasting child with ignoreLayout and a separate shared material that draws only outside the contour; sibling order can influence overlapping shadows. Ancestor masks and CanvasGroup alpha are supported by the implementation. Fade the group rather than only its Image tint to fade an exterior shadow with its panel. Rounded corners are visual only; RectMask2D and raycasts remain rectangular.

No draw-call reduction is promised. Batching depends on material, texture, masks, ordering and compatible adjacent graphics. Distinct recipes, shadows, masks and text may split batches. Layer computations are guarded by uniform conditions; GPU branch efficiency requires measurement.

## Qualification

Import Presentation/ProceduralGuide.aui or Demo/Views/Gallery/ProceduralRuntimeDemo.aui (the latter requires AUI preparation). Hover/press the two differently sized gold controls, resize their row, and scroll the clipped list. In the runtime example, both buttons update the bound heading through original generated handlers. Check both eyes in single-pass instanced stereo, different world scales, stencil and soft RectMask2D clipping, CanvasGroup alpha and Frame Debugger batching.

The Unity EditMode tests inspect the imported prefab's material sharing, state transitions, outer shadow and mask hierarchy; a camera test probes actual rendered pixels at three canvas scales and resizing. The runtime sample test checks the original Image references and guard on sprite/material setters. No Unity Editor or shader compiler was available here; these tests, rendered appearance, stereo, Udon compilation and performance remain unexecuted.

## Provenance

The consolidated shader adapts the supplied SilentUISDF.shader, SilentUISDF 1.shader and UISDF.shader, retaining their layered surface construction and HSV conversions. The supplied corner math credits Inigo Quilez; revised curve distance, derivative-based sizing, compositing and masking are in SdfPanel.shader.

## Executed numerical checks

CPU reference equations: 28,125 distance evaluations, 144 corner and 144 straight-edge checks, and 4,958 nonsingular UV Jacobians passed. Maximum relative dimension reconstruction error was 2.93e-12 in double precision; the curve-boundary distance change was 0.0002 for a 0.0002-unit probe. Premultiplied source-over of alpha 0.4 and 0.25 yielded 0.55. These are numerical checks, not Unity or GPU results.
