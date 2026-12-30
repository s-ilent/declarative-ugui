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
- Stops and most decorations are bake-only. Native animated targets support the geometry-state subset described below. Existing native Selectable/Animator/tween and original AUI runtime animate background tint/opacity rather than individual material uniforms. On a procedural panel a plain state background color tints the existing gradient. Runtime classes do not replace its baked decoration; sprite and material setters deliberately leave its procedural material intact. Unsupported targets and state material changes are diagnosed.
- Custom materials retain the old material() / material attribute route. Editor-only Images/panels can clone an explicit material using `shader-properties: float(_Name, 0.4), color(_Tint, #fff), vector(_Params, 1 2 3 4)`. Shader property type and name are checked; source assets are never mutated. On procedural surfaces, override only independent decoration parameters (_Softness, _ColorAffectInner, _Fill, _HSVShift, _HSVDir, _Radial, _RadialColor, _RadialSoftness). Stencil, clipping, texture and generated geometry properties are reserved. No custom material override on the Udon runtime path yet.

## Feathered solid backdrops

```css
.dialogue {
  background: rgba(0,0,0,.86);
  border-radius: 22;
  background-feather: 32 72 48 42;
}
.banner {
  background: rgba(0,0,0,.79);
  border-radius: 18;
  background-feather: 26 105;
}
```

`background-feather` accepts 1–4 nonnegative absolute layout-unit lengths, using CSS edge order top/right/bottom/left (two values: vertical/horizontal). `none` or all zero disables expansion. A zero individual edge is unfeathered apart from antialiasing. Solid background alpha is constant throughout the rounded interior and falls to zero outside, with independently scaled axes at corners. Inset border bands retain their own colors and alpha; a decorative line can be a thin child. CanvasGroup alpha fades all layers together.

The existing SDF shader uses the dedicated `DUI_SDF_FEATHER` tier, with real expanded Image geometry and no texture. The non-raycasting child ignores layout and sits behind content; the owner's original Image is transparent but retains its raycast rectangle and runtime reference. Ancestor RectMask2D and stencil Mask clip the expanded graphic normally. Don't clip the feathered owner itself; use an enclosing or inner clipping panel.

Supported on panel/div and SDK-free native modal. Both runtime importers share the baker without extra runtime scripts. Distances, fill color/alpha and border bands are baked; animate group opacity rather than background tint. This first implementation supports solid fill, circular corners, two inset borders and optional exterior shadow. Layer gradient fills, alternative curves, inset shadows, state morphs and custom shader overrides separately. Identical recipes share materials across owner dimensions. Non-feathered materials retain their previous tiers.

Open **FeatheredBackdrop.aui** in the presentation feature guides: a multiline dialogue and a broad thin notification over an independently authored bright waterfront scene.

## Geometry and batching

The shader reconstructs quad axes by inverting the screen-space UV Jacobian against interpolated UI mesh positions. The input is a simple, sprite-less Image whose UV0 covers its full quad. No per-size materials, generated backgrounds, auxiliary vertex stream or custom runtime behaviour. Radius/border/blur are mesh/canvas layout units: nested scaling baked into the UI mesh can change apparent thickness. Singular projected quads are discarded. Circular SDF uses distance-space derivatives; alternative curves approximate nearest distance on bounded diagonal curves, with adjacent straight edges included.

One material is shared by identical normalized decoration recipes within the same imported .aui; dimensions and vertex tint are not in the key. Distinct views have separate subassets. Stencil depth creates Unity's normal modified materials. Exterior shadows use one expanded non-raycasting child with ignoreLayout and a separate shared material that draws only outside the contour; sibling order can influence overlapping shadows. Ancestor masks and CanvasGroup alpha are supported by the implementation. Fade the group rather than only its Image tint to fade an exterior shadow with its panel. Rounded corners are visual only; RectMask2D and raycasts remain rectangular.

No draw-call reduction is promised. Batching depends on material, texture, masks, ordering and compatible adjacent graphics. Distinct recipes, shadows, masks and text may split batches. Layer computations are guarded by uniform conditions. Two inexpensive imported material tiers are selected after typed overrides:
- `DUI_SDF_FLAT`: undecorated square fills with no extra softness. Uses native quad rasterization, no UV Jacobian or SDF evaluation. This intentionally omits the full shader's straight-edge alpha ramp.
- `DUI_SDF_ROUNDED`: undecorated circular rounded fills (or zero-radius shapes with softness). One distance evaluation and no gradient, shadow, border, HSV or radial layer code.
- No tier keyword: full shader, including alternative corners and all decorations. Circular decorated configurations use `DUI_SDF_CIRCULAR`; geometry morph uses `DUI_SDF_MORPH` or `DUI_SDF_MORPH_CIRCULAR`. This remains the default for manually authored materials. Do not add tier keywords to hand-authored materials unless the entire configuration satisfies their restrictions.

Ten mutually exclusive shader variants multiply the existing stencil/clip combinations, for 40 combinations before platform/stereo expansion. Three additional tiers specialize common control recipes:
- `DUI_SDF_SHADOW` and `DUI_SDF_SHADOW_CIRCULAR`: expanded exterior-shadow children use only the contour and translated shadow distance. The circular tier also omits the diagonal curve solver.
- `DUI_SDF_SURFACE_CIRCULAR`: circular or square gradient/border surfaces with no active HSV, radial, bevel or inset shadow effects. This retains the full gradient-stop and two-band border arithmetic without the rest of the layer stack. Classification happens after typed overrides; any active excluded effect uses the general decorated tier instead.

 Circular decorated and circular morph recipes omit the alternative-curve solver; the default full shader and the unrestricted morph variant retain it. Material keys and asset identifiers are unchanged. Stencil copies retain the material's keywords. GPU branch efficiency and real draw-call counts still require measurement.

## Qualification

Import Presentation/01 Feature Guides/ProceduralGuide.aui or Demo/Views/Gallery/ProceduralRuntimeDemo.aui (the latter requires AUI preparation). Hover/press the two differently sized gold controls, resize their row, and scroll the clipped list. In the runtime example, both buttons update the bound heading through original generated handlers. Check both eyes in single-pass instanced stereo, different world scales, stencil and soft RectMask2D clipping, CanvasGroup alpha and Frame Debugger batching.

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

## Direct procedural geometry transitions

For native buttons using `animate="true"`, or their existing `state-owner="button"` decorative targets, normal and pointer states can now specify corner radii and the two inset border widths directly:

```css
.morph {
    border-radius: 2 6 2 6;
    background: linear-gradient(180deg, #647f9e, #24394d);
    border: #c5e2fd;
    border-width: 1;
    border2-color: #6886a8;
    border2-width: 1;
    transition: all 180ms linear;
}
.morph:hover { border-radius: 18 22 18 22; border-width: 4; border2-width: 2; }
.morph:pressed { border-radius: 10 14 10 14; border-width: 2; border2-width: 0; }
```

This is a true SDF parameter interpolation, not a crossfade between two pictures of different shapes. The immutable material carries the two endpoint radius vectors, width ranges and authored background tint. Existing Animator, VRCTween and LitMotion backends interpolate the normalized weights in Image RGB; alpha is still independent and can be faded with CanvasGroup. Geometry is decoded in the shader, so borders, bevels and inset shadows follow the moving contour. No extra graphic, per-size material, property block, per-instance material or custom runtime behavior is needed.

There are three independent channels: R interpolates all four radii along one segment; G and B interpolate the widths separately. All authored state radii must lie on that segment (including the normal state). States without an override use the normal value. Non-collinear radius states, simultaneous background tint transitions on that Image, and moving exterior shadows are diagnosed rather than approximated. Use a separate decorative target for tint transitions. Gradient stops themselves remain immutable. The original bound/Udon runtime does not accept these geometry states yet; this uses the existing native presentation path, including its optional VRCTween backend.

RGB is quantized by the UI mesh, and may be converted by Unity's Canvas. The shader reverses default linear-workflow RGB conversion per vertex. If the hosting Canvas is explicitly configured to keep vertex colours in gamma space in a linear project, set `shader-properties: float(_MorphRawWeights, 1)` on morph targets. See Unity's [2022.3 Canvas.vertexColorAlwaysGammaSpace](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Canvas-vertexColorAlwaysGammaSpace.html). No other Canvas settings are changed; raw-mode selection and precision must be checked on actual Unity canvases. Eight-bit vertex colour precision limits very large or very slow shape motions.

ProceduralGuide includes two differently sized buttons sharing the same morph material. The compiler tests exercise valid and invalid state contracts; the import test checks shared material, endpoints and actual Animator clip channels. All Unity tests and the optional tween backend playback remain unexecuted here.

### Executed software qualification

The translated GLSL fragment path was tested against independent static material parameter values, using Color32-quantized weights, across three corner modes, three logical sizes, two projections and four weight sets: **72 comparisons**, maximum error one RGBA8 byte. Morph half-opacity differed by at most 0.5 byte. The software draw benchmark measured 1.3320 ms/draw for the decorated full path and 1.3931 ms/draw for the decorated morph path in that run (5 trials of 80 draws, 640x480, llvmpipe). These timings are not GPU ISA cost or VR frame times; the configurations differ. The GLSL comparison exercises the fragment math, not Unity's vertex colour conversion, ShaderLab, animation playback, masks or stereo. Unity and a physical GPU were unavailable. The supplied DXC/Radeon offline toolchain was recovered separately and used for the ISA qualification below.

## RDNA offline shader cost qualification

Recompiled standalone extracted pixel shader functions using DXC 1.10.2611.19, ps_6_2, O3, Vulkan 1.1 SPIR-V, and the v13 offline Radeon analysis lab (LLPC and SHAE). Targets gfx1100, gfx1151, gfx1201, wave64. No actual GPU was used. ShaderLab, vertex shader, stencil state, stereo, Unity batching and D3D compilation are not part of these numbers.

The original diagonal solver repeatedly selected curve type inside an eight-step unrolled search. Selecting polynomial coefficients once and using conditional selects retains the same curve and iteration count. The direct UV determinant calculation also eliminates redundant normalization divisions. A fixed-count non-unrolled loop was tested but not retained: it had lower static code size while raising compiler VGPR counts on RDNA3 and leaving the loop's dynamic execution unresolved.

gfx1100, without clipping, original staged fragment versus optimized:
| Tier | Static ISA lines | Non-memory class-weight sum (not cycles) | VGPR |
| --- | ---: | ---: | ---: |
| Flat | 40 → 40 | 123 → 123 | 9 → 9 |
| Rounded | 212 → 210 | 842 → 833 | 25 → 24 |
| Unrestricted decorated | 2368 → 1974 | 12269 → 8150 | 36 → 38 |
| Unrestricted morph | 2382 → 1988 | 12271 → 8130 | 41 → 43 |
| Circular decorated specialization | 1974 → 795 | 8150 → 3489 | 38 → 27 |
| Circular morph specialization | 1988 → 810 | 8130 → 3469 | 43 → 29 |

gfx1151 and gfx1201 show the same substantial static code and register reduction from circular specialization. All initial and optimized variants compiled with zero reported scratch bytes and no unknown opcodes in the v13 cost model. The static weights count both sides of branches and are not a prediction of runtime cycles; the unrestricted path can skip the alternative-curve code. The additional circular variants are justified here by native ISA size and lower allocated registers, not the earlier software draw-time comparison (which did not favor the circular prototype). Actual VR GPU profiling is still required.

Software comparison of old and optimized equations: 240 rendered comparisons (three curves, five dimensions including 0.001x0.002 and 30000x18000, three projected skews, multiple morph weights) on llvmpipe. Maximum difference one RGBA8 byte; no channel differed by more than two. This is fragment math validation only.

Use the separate `Tools~/sdf-reference/isa.py` exporter with the offline lab. It extracts the real fragment functions, substitutes only the standalone input/Unity macro boundary, and reports static instruction and register metrics without copying the Radeon toolchain into this repository.

Circular-specialized and generic optimized fragments were also compared across 75 rendered cases, with zero differing RGBA8 channels. All six final fragment tiers were compiled for the three targets with clipping/alpha-clip off and on (36 final configurations). In particular the clipped gfx1100 circular morph uses 841 static lines, 32 VGPRs and a non-memory weight sum of 3597, versus 2018, 46 and 8258 for the unrestricted clipped morph. The shader exporter command is:

```sh
python com.declarative.ugui/Tools~/sdf-reference/isa.py --lab /path/to/extracted/rga-min --out /tmp/dugui-isa
```

The Unity render regression for intermediate geometry uses both Canvas colour modes and CanvasGroup alpha, comparing the actual shader material against separately assigned static geometry. It has not been executed in Unity.

## Native control parts

The SDK-free native authoring backend accepts the same procedural declarations on built-in Slider, Toggle, TMP_Dropdown and TMP_InputField graphics. The slider's ordinary background is its track; the select/input background is the header, and a toggle's ordinary background is its row. Prefix the existing decoration properties with the part name for independent recipes:

```xml
<slider id="level" value=".6" style="height: 32; background: #192534; border-radius: 3;
  fill-background: linear-gradient(90deg, #407e9b, #91d5d2); fill-border-radius: 3;
  thumb-background: #dde8ef; thumb-border-radius: 10"/>
<progress id="buffer" value=".74" style="height: 12; background: #192534; border-radius: 6;
  fill-background: #91d5d2; fill-border-radius: 6"/>
```

Part names: slider `fill`, `thumb`; progress `fill`; toggle `box`, `mark`; select `popup`, `option`, `selection`. A part requires an explicit color or gradient background. Supported decoration suffixes are background, border, border-radius, corner-curve, border-width, border2-color, border2-width, box-shadow (inset only), bevel, radial-overlay and hsv-gradient. A color-only part uses the square variant. The legacy sprite paths remain the default for untouched parts. Materials are shared by recipe, not control size.

For native hover/pressed/selected/disabled tint use `thumb-background` (slider), `box-background` (toggle), `background` (select or input) and `option-background` (dropdown item). These use Unity's existing Selectable ColorTint and linear transition duration, not a new state machine. The selected state is Unity navigation focus; checked toggles and the current dropdown option use their existing mark graphics, independently of navigation focus. Gradients, geometry and border colors on parts are immutable. A progress control is a built-in non-interactable Slider with no handle or navigation; set its value in normal Unity scripts or via inspector UnityEvents.

The existing ProceduralGuide includes shared slider recipes, disabled controls, a buffer indicator and a styled dropdown. Resize the view and drag slider endpoints, tab through the controls, toggle the checkmark, open the dropdown and change selection. Inspect disabled and pressed tints, and verify full-quad Images, masks, CanvasGroup fade and sharing using Unity's Frame Debugger. The new EditMode tests have not been executed in Unity. 

### Bound runtime sliders

Managed and VRChat runtime builders use the same immutable panel recipes for the track, fill and thumb. In those runtimes `fill-background` and `thumb-background` are independent cascade color channels, with ordinary state rules, transitions and color bindings. Explicit recipes reserve those graphics so legacy text `color` and `icon-color` no longer overwrite their tint. Gradient stops and geometry remain baked, and a class change cannot introduce a new material recipe. A tint binding requires an explicit normal-state recipe. Runtime selects are described below. Native authoring retains its Selectable restrictions. Unity import, actual UI rendering, Udon compilation and Play Mode interaction still require qualification.

### Bound runtime progress

Use `<progress id="meter" bind="{level}" min="0" max="1" style="height: 12; background: #192534; border-radius: 6; fill-background: #91d5d2; fill-border-radius: 6"/>` in either runtime. The float binding is one-way: the meter has no pointer target, handle, navigation or value-change signal. An unbound meter can instead specify a literal value. The actual fill rectangle grows with the normalized value (clamped by Unity Slider), and both graphics share the same immutable recipes as other controls. Fill tint bindings use the existing runtime channel. A bound slider publishing the same global float updates the meter, even without an onchange handler; per-row item bindings remain controller-driven. The compiler rejects invalid bounds, a simultaneous literal and binding, and pointer-state rules on progress. Unity import and interaction tests are pending.

### Bound runtime toggles

Use `<toggle id="monitor" bind="{monitoring}" style="box-background: #273747; box-border-radius: 4; mark-background: #91d5d2; mark-border-radius: 3">Monitor</toggle>` on the managed or VRChat runtime. The ordinary background remains the row; the box and mark have independent baked recipes and independent background tint channels. The existing Button signal, SetToggle/SetSelected, and state cascade drive the checkmark and all tint transitions. Checked state is not lost when a toggle is disabled. The leading box is 18 layout units with a six-unit label gap; the mark is inset four units. If one part is omitted it retains a conventional neutral box or check sprite. Runtime procedural toggles currently support literal/keyed labels or no label, not custom children or icon attributes; unstyled toggles are unchanged. Native authoring continues to use Unity Toggle. Unity interaction and Udon compilation require qualification.

### Bound runtime dropdowns

The existing managed/VRChat select header uses ordinary SDF panel declarations. Its detached popup, options and selection marks use `popup-*`, `option-*` and `selection-*` recipes. An explicit popup is independent of the header; without an explicit popup a procedural header supplies the baked popup recipe. Legacy sprite-only dropdowns retain their original header-to-popup tint coupling.

`popup-background` can be bound or animated through the header's states. The parent select's normal `option-background` and `selection-background` recipes supply each row's immutable material and starting tint. Their state declarations are projected onto the option's existing hover/pressed/selected/disabled cascade, rather than reacting to the header's pointer. Matching named transitions are projected onto those rows; if provided, they replace the option's transition list. Unspecified states still use ordinary option rules. Use the parent recipe for normal tint, not a competing normal option background. Option/selection geometry and projected parent state rules are baked, so runtime class changes cannot introduce or change those recipes; direct parent option/selection tint bindings are not supported. Selection marks are non-raycasting trailing 14-unit graphics, visible only for the current option. Reserved options share the same materials and state rules. The legacy theme's hover border on a procedural select is omitted (author-defined border state swaps remain errors); use background tint states instead. Unity compilation and interaction qualification remain pending.

### Bound runtime text fields

Use `<input id="search" bind="{query}" placeholder="Search" maxlength="32" style="background: #172532; border-radius: 6; border: #789; border-width: 1"/>` with the existing input binding and submit/change handlers. The field's native raycast Image is the SDF surface, with shared baked geometry, borders, gradients and shadows. Animate background tint, text colour and opacity through normal AUI state rules. The built-in theme's legacy hover border is ignored for procedural fields; explicit author border changes remain invalid.

For procedural runtime inputs, `:selected` indicates an active edit session, not a persisted value. It starts when the input adapter accepts the request and clears on submit, cancellation or retargeting. On VRChat it describes the armed keyboard session, not reliable native keyboard focus; the armed-panel timeout also clears the highlight while retaining the original late-submit routing. Managed inline text, caret and hint inherit the live label colour, including changes during an edit. Disabled state retains priority. Static native authoring continues to use its existing Selectable styling path. Unity interaction testing remains required.

### Runtime control audit

All procedural controls use the same full-quad shader and immutable material recipes. The existing serialized-prefab audit now checks actual Udon heap graphic tables, ownership, procedural materials, sprite-less Simple geometry, slider fill/thumb references, and non-raycasting decorative marks. This runs as part of the gallery import checks, not merely on the editor proxy. Static authoring, managed and VRChat still need graphics-enabled import and Play Mode/client qualification. Existing shader-reference and render tests cover the fragment tiers, perspective, masking and CanvasGroup opacity; this change does not assert new GPU measurements.

The runtime resolves state declarations to their final winning tint per property before issuing a tween. It no longer creates a baseline tween only to cancel it immediately for each matching state declaration. Baked procedural fields ignore legacy sprite/material/border state writes. Initial theme application honors instant resolution; over-capacity state rules log a warning rather than disappearing silently (the existing 16-rule per-element limit remains). Dropdown relabeling/resizing only retints rows whose selection actually changes, clears the header when no rows are shown, restores the selection mark when rows return and ignores clicks on reserved inactive rows.

### Shadow and common-surface specialization

The new tiers remove entire unused fragment paths at compile time, rather than assuming that the GPU eliminates uniform branches or their register pressure. Material recipe identifiers, dimensions, stencil handling and premultiplied alpha stay unchanged. The original full material remains the reference and hand-authored default. The offline fragment verifier now covers shadow opacity, zero/nonzero blur, all corner curves, asymmetric radii, three sizes, two projections and gradient/border surfaces with 0/2/3/4 stops. The ISA exporter includes all three new tiers. The historical RDNA and software timings above predate these tiers; new ISA, physical GPU timings and Unity qualification are required before claiming measured speedups.

Executed a fresh offline check of the staged fragment: mechanically translated the current fragment functions to GLSL, verified the transferred source fingerprint, compiled all nine tiers under Mesa llvmpipe (LLVM 19.1.7), and compared RGBA8 captures at 320×240. Across two runs, all 108 general-shadow, 36 circular-shadow and 72 circular-surface comparisons had zero differing channel bytes per run. Inputs included three logical sizes, two projections, three vertex alpha values, three shadow corner types, zero/nonzero shadow blur and 0/2/3/4 surface stops. The shadow comparisons also verified nonempty reference output for all nonzero-alpha cases. This used an independent minimal EGL harness implementing the new cases, not execution of the full checked-in verifier. Software timings varied substantially between runs and did not establish a reproducible speedup; these tiers are static reductions in reachable fragment paths, pending native ISA and target GPU measurement. Mask, stereo and Unity importer behavior were not executed.

### RDNA qualification of the nine tiers

Executed a complete native offline ISA pass for the shader in commit `db4cb43`, which remained unchanged at qualification. The extracted fragment body (comments removed, each nonempty line trimmed, LF separators, no trailing newline) was checked against the repository source before compilation: SHA-256 `b5d794e72f1f4019535b7857b0ba706bf65c245b7d6a274e67ccc567fce11a44`. The standalone wrapper uses the same vertex-to-fragment inputs and macro definitions as `Tools~/sdf-reference/isa.py`. DXC 1.10 (5607-b6a4228f; 1.10.2611.19), ps_6_2, HLSL 2021, O3, native-16-bit option enabled, SPIR-V Vulkan 1.1, bundled AMD LLPC and SHAE, v13 static cost model. The shader's arithmetic remains float; enabling native 16-bit types does not convert it to FP16.

All **54** fragment configurations compiled: nine tiers, three architectures and clipping/alpha-clip jointly off or on. All reported wave64, zero scratch bytes and no unknown cost-model opcodes. The following cells are **static ISA instruction lines / non-memory class-weight sum (not cycles) / compiler VGPR count**. The full and circular tiers are the appropriate reference variants for unrestricted and circular specializations respectively.

| Variant | gfx1100 | gfx1151 | gfx1201 |
|---|---:|---:|---:|
| full | 1974 / 8150 / 38 | 1974 / 8094 / 38 | 2025 / 8000 / 33 |
| full-clip | 2009 / 8289 / 42 | 2013 / 8235 / 42 | 2060 / 8141 / 37 |
| flat | 40 / 123 / 9 | 43 / 117 / 9 | 40 / 119 / 9 |
| flat-clip | 86 / 302 / 11 | 95 / 298 / 11 | 89 / 300 / 11 |
| rounded | 210 / 833 / 24 | 213 / 825 / 24 | 213 / 822 / 24 |
| rounded-clip | 246 / 980 / 25 | 256 / 974 / 25 | 253 / 971 / 25 |
| circular | 795 / 3489 / 27 | 798 / 3433 / 27 | 814 / 3409 / 27 |
| circular-clip | 831 / 3628 / 31 | 836 / 3574 / 31 | 852 / 3550 / 31 |
| morph | 1988 / 8130 / 43 | 1992 / 8041 / 40 | 2053 / 7947 / 35 |
| morph-clip | 2018 / 8258 / 46 | 2028 / 8171 / 43 | 2087 / 8077 / 38 |
| morph-circular | 810 / 3469 / 29 | 815 / 3380 / 29 | 841 / 3356 / 29 |
| morph-circular-clip | 841 / 3597 / 32 | 852 / 3510 / 32 | 874 / 3486 / 32 |
| shadow | 720 / 2854 / 28 | 723 / 2854 / 28 | 732 / 2821 / 23 |
| shadow-clip | 753 / 2994 / 32 | 761 / 2996 / 32 | 766 / 2957 / 27 |
| shadow-circular | 237 / 951 / 21 | 241 / 951 / 21 | 242 / 946 / 21 |
| shadow-circular-clip | 268 / 1102 / 25 | 277 / 1104 / 25 | 273 / 1099 / 25 |
| surface-circular | 378 / 1699 / 23 | 381 / 1670 / 23 | 392 / 1662 / 23 |
| surface-circular-clip | 411 / 1832 / 25 | 420 / 1805 / 25 | 426 / 1797 / 25 |

For clipped variants, unrestricted shadow specialization cuts the static non-memory weight by 63.6–63.9% relative to full, with 10 fewer compiler VGPRs. Circular shadow specialization cuts it by 69.0–69.6% relative to circular, with six fewer VGPRs. Circular gradient/border specialization cuts it by 49.4–49.5%, also with six fewer VGPRs. The clipped general shadow's SGPR count is 22/22/26 versus 34/34/34 for full; clipped circular shadow is 21/21/23 versus 34/34/34 for circular. Clipped circular surface retains 34 SGPRs.

These results support retaining all three specialization tiers. They do **not** establish dynamic instruction counts, actual wave occupancy, measured GPU time or frame-time savings: the general tiers can skip inactive layer branches and the class-weight sum includes unreachable paths for a particular recipe. The cost model's timeline does not support all branch instructions, so no cycle estimates are reported. These are standalone Vulkan fragment compilations, not Unity's D3D or stereo variants. Independent clipping-only and alpha-clip-only configurations were not run. Physical GPU timing and Unity import/render qualification remain outstanding. Reproduce the matrix with the existing `isa.py --lab /path/to/extracted/rga-min --out /path/to/results` command. No compiler binaries or generated ISA dumps are added to this repository.

### Alternative corner solver: midpoint and squared-distance reduction

The eight-step bounded diagonal-curve search now tracks a binary-fraction midpoint with a halving displacement. It reconstructs the same final bracket before the existing segment projection. The projected curve and two adjacent straight-edge distances are compared in squared layout units, then only the winning square root is evaluated. No iterations, corner modes, radius constraints, antialiasing or sign tests are removed.

Native DXC/LLPC tests used the preceding nine-tier fragment matrix as the baseline, with the same v13 cost model and native-16-bit option. The clipped affected tiers are shown below as **static non-memory weight (not cycles) / compiler VGPRs**, before → after.

| Target | Full | General shadow | General morph |
|---|---:|---:|---:|
| gfx1100 | 8289 / 42 → 7879 / 39 | 2994 / 32 → 2830 / 29 | 8258 / 46 → 7848 / 43 |
| gfx1151 | 8235 / 42 → 7825 / 39 | 2996 / 32 → 2832 / 29 | 8171 / 43 → 7761 / 40 |
| gfx1201 | 8141 / 37 → 7741 / 35 | 2957 / 27 → 2797 / 25 | 8077 / 38 → 7677 / 36 |

On gfx1100 the six recompiled affected clipped/unclipped variants all improved in static weight and allocated VGPRs. The available unaffected gfx1100 tier reports retained their previous weight and register counts. All reported candidate matrix rows had zero scratch bytes and no unknown opcodes. The full 54-configuration rerun timed out; the table above is the completed affected clipped subset, not a claim that the entire matrix ran again.

Three additional alternatives were compiled as disposable prototypes: midpoint alone, comparing squared distances alone, and moving the circular fallback distance calculation into its branch. The combined midpoint/squared-distance version gave the strongest gfx1100 result; moving the circular calculation increased cost. Explicit native half-precision compositing was also tested, with a broad Premul/Over/Layer conversion and a narrower Over-only conversion. In the clipped full tier, weights increased from 8289 to 8516 and 8419 respectively. In the clipped circular-surface tier, they increased from 1832 to 2021 and 1842. The broader conversion reduced full-tier allocated VGPRs by one, but did not justify the increased static weight and additional precision risk. Neither FP16 prototype is shipped; color, geometry, derivatives, reciprocal-sensitive calculations and alpha remain FP32. This does not rule out future half-precision designs with fewer conversion boundaries.

The independent Mesa llvmpipe fragment comparison compiled old and new unrestricted, shadow-only and morph paths. Across four logical sizes (including 8×8), two projections, two alpha values, parabolic/cubic corners and zero/nonzero exterior blur, 32 decorated surface and 64 shadow comparisons had zero RGBA8 byte difference; 32 morph comparisons differed by at most one byte. These are translated-fragment pixel tests, not Unity rendering. The unchanged circular paths are compiled out of the revised solver. Actual Unity compilation, stereo and physical GPU profiling remain necessary; static weight and compiler registers are not direct frame-time measurements.

### Shared quad reconstruction and gradient experiments

The quad Jacobian still uses 3D mesh-position derivatives, the relative singularity test and FP32 arithmetic. Move the magnitude of the determinant reciprocal outside the two vector lengths: the reciprocal scales two scalars instead of six vector components. The absolute determinant is important for reflected canvases. No extra vertex channels, material properties, shader variants or geometry assumptions are added. The change is algebraically equivalent for nonsingular finite inputs; it is not a guarantee of bitwise equivalence for extreme FP32 underflow/overflow inputs.

Compiled four representative clipped fragment tiers for each of gfx1100, gfx1151 and gfx1201 with the same DXC/LLPC v13 workflow. Values are static non-memory class-weight sums (not cycles).

| Target | Full | Rounded | Circular surface | Circular shadow |
|---|---:|---:|---:|---:|
| gfx1100 | 7879 → 7859 | 980 → 960 | 1832 → 1812 | 1102 → 1082 |
| gfx1151 | 7825 → 7805 | 974 → 954 | 1805 → 1785 | 1104 → 1084 |
| gfx1201 | 7741 → 7721 | 971 → 951 | 1797 → 1777 | 1099 → 1079 |

All 12 selected production candidate reports have zero scratch, no unknown cost-model opcodes and unchanged compiler VGPR counts: full 39/39/35 across the targets, all three specialized tiers 25. This is a small shared reduction, not a new material tier or measured hardware speedup.

Two other prototypes were evaluated, not shipped. Explicitly sharing the AA reciprocal across coverage and borders further reduced the gfx1100 clipped circular-surface weight to 1791 when combined with quad reconstruction, but raised the full shader from 39 to 40 VGPRs (also +1 on the other two targets). Prefer the consistent register-neutral quad-only result. A gradient active-interval selection prototype included a fallback for narrow overlapping stop ramps, so it preserved the grammar's close-stop behavior rather than silently changing it. Its clipped gfx1100 full and circular-surface weights were 8634 and 2621 respectively, versus 7879 and 1832 for the prior baseline. Retain the existing gradient calculation rather than adopt this regression.

Mechanically translated the exact baseline and quad-only candidate fragment bodies to GLSL and ran the independent Mesa llvmpipe EGL harness at 320×240. All eight non-flat tiers passed 32 comparisons each: four logical sizes including 8×8, orthographic/projectively skewed quads, unrotated/rotated quads, and positive/reflected winding. Across all 256 RGBA8 image comparisons the maximum byte difference was zero. The cases included asymmetric corners, decorated gradients, exterior shadows and geometry morphs. The flat variant does not call QuadSize. This is translated-fragment validation rather than Unity ShaderLab, masking, actual stereo rendering or target hardware profiling. The full 54-configuration matrix was not repeated; the 12 compiled representatives above are the new native results.

### Material reuse and incremental regeneration

Material identity now canonicalizes inactive generated panel settings **after** typed overrides and morph endpoints are applied. Transparent inset shadows, bevels and radial overlays, zero HSV shifts, nonpositive additional softness, invisible border colours and redundant fill/tint overrides no longer create distinct materials when they cannot affect output. Zero-radius nonmorph shapes share regardless of curve type. Active recipe values are not quantized; gradient stops, visible colours, radii and animation endpoints remain distinct. Invisible first border widths still offset a visible second band; shadow slots retain their original order around the bevel. Custom external material overrides keep their original identity rules.

The importer revision is advanced to regenerate normalized subassets. Scene regeneration indexes imported Material subassets once per writer, rather than reloading and scanning the entire asset for each distinct recipe. A lookup of the previous exact key is retained for older assets; reimport to consolidate those materials. Existing already-canonical keys are preserved, but previously redundant keys may disappear after reimport. Avoid direct references or edits to generated material subassets. Preview uses the same normalization and existing lifetime management.

This is per-import sharing, not a global runtime material pool. Compatible adjacent Images can batch when their material, texture, stencil and canvas ordering agree; text, masks and exterior shadow children may still split batches. The new EditMode regression tests compare actual shared Material references and protect visible recipe differences. They require Unity to execute; no draw-call or timing measurements are claimed.

### Inspect procedural graphics and material reuse

Open **Procedural graphics and materials** in the imported .aui inspector or either AUI live preview window. The report scans the actual built Image hierarchy (including inactive pages and reserved templates), groups base material object references, displays per-tier counts, hierarchy-enabled uses, the most-used recipes, same-key separate objects, and exterior-shadow, Canvas and ancestor-mask counts. Invalid full-quad geometry, conflicting shader keywords and raycasting exterior shadows are flagged. Material names can be pinged in the editor. A repeated generated key is a useful inspection hint, not proof that edited materials are equivalent.

The foldout is lazy; the imported report refreshes on asset dependency changes, and the live report refreshes on successful preview rebuilds or root replacement. Use Refresh graphics report for manual hierarchy changes. A retained last-good preview is explicitly labeled. Neither report calls materialForRendering, creates stencil copies, forces a Canvas update or mutates the hierarchy. Counts include inactive objects; hierarchy-enabled does not mean unculled, nontransparent or on screen. Mask counts describe enabled ancestors, not stencil depth or effective clipping. Base material sharing is not actual batching: use Unity Frame Debugger for draw calls. A focused EditMode fixture covers reference counting, hidden objects, duplicate keys, tiers, mask ancestry and geometry diagnostics; Unity execution is still required.

### Procedural scrollbar chrome

Native scroll views can author two independent immutable panel recipes without rounded sprite textures:

```css
scroll {
  scrollbar-track-background: #192b3a;
  scrollbar-track-border-radius: 8;
  scrollbar-thumb-background: linear-gradient(90deg, #567b91, #9ac9cf);
  scrollbar-thumb-border-radius: 6;
  scrollbar-thumb-border: #8aaeba;
  scrollbar-thumb-border-width: 1;
}
```

The same panel decorations (including inset layers) apply to both parts; each declared part needs an explicit background. Exterior shadows, bound declarations and authored pseudo-state styles on scrollbar parts are unsupported. The ordinary Unity Scrollbar owns dragging, click paging, handle sizing and its native Selectable tint; ScrollRect owns visibility, viewport expansion and axis changes. Both the native authoring importer and original AUI runtime builder use the same chrome factory, including the managed projection and live preview. Omit either recipe to retain that part's legacy sprite. Reverting a recipe clears its SDF material and restores the sliced sprite contract. The existing scrollbar geometry and hidden/auto behavior are unchanged; keep=visual retains the existing visual when regenerating layout. The procedural galleries now use both recipes. This removes the need to fetch rounded sprites for these parts, not the package's shared legacy sprite dependencies.

Compiler and imported prefab regression fixtures cover valid recipes, rejection of unsupported states/shadows, native handle references and full-quad materials. Unity compilation, import and runtime scrolling remain to be qualified.

### Sprite-less control symbols

Set `control-symbols: procedural` on a toggle or select. The built-in checkmark and dropdown chevron are drawn as two round-ended segments on a sprite-less Image; a dedicated shader does not increase the panel shader's tier count. It uses the same aspect reconstruction, premultiplied alpha, CanvasGroup, stencil, RectMask2D and stereo conventions as the panel. The normalized square shape is centered in the current rect, without a mesh modifier or extra runtime component. Colours and dimensions remain per Image, while material recipes are shared per imported view. The editor painter also supports up/left/right chevrons, plus, minus and close for future uses.

Explicit mark or selection panel recipes take precedence. This lets an existing decorated selection indicator remain unchanged while its select header becomes procedural. Ordinary native Toggle/TMP_Dropdown and AUI selection dispatch still own visibility and interaction. For AUI toggles this opts into the existing leading checkbox layout, requiring a plain label rather than an icon or child hierarchy. The option is bake-only; the fixed select symbol continues to receive icon-color changes but does not accept SetIcon sprite replacement. Legacy controls and arbitrary Lucide icons retain their previous paths. The procedural shader is included in material diagnostics. Both galleries exercise procedural select headers, and the static gallery exercises a procedural checkmark. Legacy sprite dependencies are still included for other graphics.

The normalized standalone fragment body was checked against the staged source (1173 characters, FNV-1a e37e0d7b) and compiled using the v13 DXC/LLPC lab, ps_6_2, native-16-bit option (all arithmetic here is FP32), for all three RDNA targets with clipping and alpha clip jointly disabled/enabled. All six configurations compiled, with zero scratch bytes and no unknown cost opcodes. Static non-memory class-weight sums (not cycles) and compiler VGPR counts:

| Target | Unclipped | Clipped |
|---|---:|---:|
| gfx1100 | 832 / 24 | 1000 / 25 |
| gfx1151 | 818 / 24 | 988 / 25 |
| gfx1201 | 812 / 24 | 982 / 25 |

This confirms native offline fragment compilation, not Unity's pipeline. The symbol is a texture-free scalable alternative, not evidence of lower cost than sampling a tiny icon sprite. It uses a separate base material and shader from the panel, so may split batches. Unity import, masking, stereo and physical GPU performance require validation. Compiler, material and imported control regression fixtures have been added, not executed here.

### Standalone procedural icons and the UV-space fast path

```xml
<icon id="confirm" name="check" mode="procedural" size="24"
      style="icon-color: #a9e5de"/>
<icon id="add" name="plus" mode="procedural-uv" size="24"
      style="width: 24; height: 24; icon-color: #d2c39b"/>
```

All eight built-in names (check, chevron-down/up/left/right, plus, minus, close) are now available as ordinary standalone icon elements in the native authoring backend and both AUI runtime integrations. An explicit mode chooses a literal procedural recipe rather than loading a Lucide sprite. Names cannot be bound on these fixed symbols; use icon-color for tint, including the original runtime cascade. Native authoring supports these two procedural icon modes; legacy runtime sprite icons and their binding API are preserved. The imported native icon uses size as its intrinsic preferred dimensions, which normal width/height layout can override. Generated materials remain independent of size and tint. The native authoring style whitelist also accepts control-symbols and icon-color.

The optional `procedural-uv` mode deliberately evaluates the signed distance in normalized UV space. On square geometry it produces the same normalized shape, without reconstructing the two quad axes in the fragment. On a non-square rect or nonuniformly transformed quad it stretches, by design; choose ordinary `procedural` for aspect preservation. This is an explicit authoring choice rather than an inference from dimensions that might later change through responsive layout. Existing control-symbol recipes retain the aspect-correct mode. The editor report distinguishes the two material tiers.

The new fast fragment was compiled for gfx1100/gfx1151/gfx1201 with the previous v13 DXC/LLPC configuration, and both clip modes. The normalized extracted shader fragment matches the staged source SHA-256 `12564cd974843ccd9c4d5a7c53e40fc54b51140a3cfa82fe831cf291e15e5e04` (1260 characters). All six reports were produced, with zero scratch bytes and no unknown opcodes. The enclosing parallel tool invocation timed out after reports were written; results below come from the completed report JSONs, not an assertion that every child process exited normally. Compared to the previous aspect-correct baseline, static non-memory weights (not cycles) and compiler VGPR counts:

| Target | Unclipped aspect → UV | Clipped aspect → UV |
|---|---:|---:|
| gfx1100 | 832 / 24 → 370 / 16 | 1000 / 25 → 535 / 19 |
| gfx1151 | 818 / 24 → 356 / 12 | 988 / 25 → 523 / 15 |
| gfx1201 | 812 / 24 → 354 / 10 | 982 / 25 → 521 / 14 |

The separate UV variant avoids the cost of the Jacobian calculation and aspect correction. These are offline fragment comparisons against the preceding baseline reports; neither actual GPU timings nor Unity ShaderLab/stereo qualification is claimed. Both galleries include standalone examples, and new EditMode fixtures test literal-name validation, sprite-independent import, and distinct/shared material identities. Unity execution remains outstanding.
