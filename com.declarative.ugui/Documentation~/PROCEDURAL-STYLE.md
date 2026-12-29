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

No draw-call reduction is promised. Batching depends on material, texture, masks, ordering and compatible adjacent graphics. Distinct recipes, shadows, masks and text may split batches. Layer computations are guarded by uniform conditions. Two inexpensive imported material tiers are selected after typed overrides:
- `DUI_SDF_FLAT`: undecorated square fills with no extra softness. Uses native quad rasterization, no UV Jacobian or SDF evaluation. This intentionally omits the full shader's straight-edge alpha ramp.
- `DUI_SDF_ROUNDED`: undecorated circular rounded fills (or zero-radius shapes with softness). One distance evaluation and no gradient, shadow, border, HSV or radial layer code.
- No tier keyword: full shader, including alternative corners and all decorations. This remains the default for manually authored materials. Do not add tier keywords to hand-authored materials unless the entire configuration satisfies their restrictions.

The three mutually exclusive fragment variants multiply the existing stencil/clip combinations (12 combinations before platform/stereo expansion, rather than a separate keyword for each decorative effect). Material keys and asset identifiers are unchanged. Stencil copies retain the material's keywords. GPU branch efficiency and real draw-call counts still require measurement.

## Qualification

Import Presentation/ProceduralGuide.aui or Demo/Views/Gallery/ProceduralRuntimeDemo.aui (the latter requires AUI preparation). Hover/press the two differently sized gold controls, resize their row, and scroll the clipped list. In the runtime example, both buttons update the bound heading through original generated handlers. Check both eyes in single-pass instanced stereo, different world scales, stencil and soft RectMask2D clipping, CanvasGroup alpha and Frame Debugger batching.

The Unity EditMode tests inspect the imported prefab's material sharing, state transitions, outer shadow and mask hierarchy; camera tests compare specialized and full shader pixels, check stencil and soft rectangular clipping, CanvasGroup alpha and keyword preservation, and probe three canvas scales and resizing. The runtime sample test checks the original Image references and guard on sprite/material setters. Unity Editor and Unity shader compilation were unavailable here; these Unity tests, stereo, Udon compilation and hardware GPU performance remain unexecuted.

## Provenance

The consolidated shader adapts the supplied SilentUISDF.shader, SilentUISDF 1.shader and UISDF.shader, retaining their layered surface construction and HSV conversions. The supplied corner math credits Inigo Quilez; revised curve distance, derivative-based sizing, compositing and masking are in SdfPanel.shader.

## Executed numerical checks

CPU reference equations: 28,125 distance evaluations, 144 corner and 144 straight-edge checks, and 4,958 nonsingular UV Jacobians passed. Maximum relative dimension reconstruction error was 2.93e-12 in double precision; the curve-boundary distance change was 0.0002 for a 0.0002-unit probe. Premultiplied source-over of alpha 0.4 and 0.25 yielded 0.55. These are numerical checks, not Unity or GPU results.

## Layered procedural state transitions

ProceduralGuide's wide gold button now demonstrates a different hover gradient rather than only changing tint. The original `animate="true"` and `state-owner="button"` contract drives opacity on a non-raycasting, fill-anchored SDF panel above its base and below its label. Its gradient and borders are shared immutable material recipes. Existing Animator/VRCTween/LitMotion state backends drive the fade; no material instances are animated or allocated at runtime. This is an authored overlay blend, not interpolation of individual gradient stop/radius uniforms. The original AUI runtime sample continues using its own existing tint transitions. The extra overlay is one additional graphic and can split batching.

## Software fragment qualification

Executed on Mesa 25.0.7 llvmpipe (LLVM 19.1.7), an OpenGL 4.5 software renderer. The shader's fragment functions were mechanically translated to GLSL for a headless EGL test, with vertex-interpolated tint/UV/mesh position. This exercises the shader equations and variant preprocessor, not Unity's ShaderLab compiler, UGUI batching, stereo macros, mask plumbing, or physical GPU.

- Six rounded-tier comparisons at three logical rectangle dimensions (180x80, 52x130, 360x45) with orthographic and projectively skewed quads were pixel-identical to the full shader (RGBA8).
- Six flat-tier interior comparisons were pixel-identical. At the raster boundary the expected removal of the distance ramp produced differences of up to 106/255 in alpha (not asserted as equivalent). The flat tier uses ordinary rectangle rasterization.
- Full decorated output with half vertex alpha matched premultiplied half-opacity to within one byte per channel. The rendered review includes circular/cubic bevels, asymmetrical circular corners, parabolic translucent glass, a flat fill, and a narrow-height cubic panel.
- Median wall-clock milliseconds per repeated 640x480 software draw (5 trials of 80 draws, including synchronization): flat full 0.3918, flat specialized 0.1257; rounded full 0.5144, rounded specialized 0.3770. These are CPU software-renderer measurements, not RDNA ISA costs or VR frame times. A separate circular-decorated prototype rendered identically but was slower (0.6296 vs 0.7587 ms/draw in one run), so it was not retained.

Run the real Unity EditMode suite before claiming shader variant build support, mask correctness or stereo compatibility. Use Frame Debugger for batches and a graphics profiler on the target GPU for actual hardware costs.

To reproduce the offline comparison on Linux with Python, NumPy and Mesa EGL/OpenGL, run `python com.declarative.ugui/Tools~/sdf-reference/verify.py`. It translates the current checked-in fragment functions rather than maintaining a second copy of the shader. It does not require a Unity project or write assets.
