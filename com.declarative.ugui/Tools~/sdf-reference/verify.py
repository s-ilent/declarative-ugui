#!/usr/bin/env python3
# SPDX-License-Identifier: MPL-2.0
"""Offline fragment qualification: translate the current SDF shader to GLSL.

Linux, Mesa libEGL/libGL and NumPy required. No Unity includes are emulated.
This tests fragment equations, not Unity/HLSL, stereo, mask or batching behavior.
Run from any directory; the source is resolved relative to this script.
"""
import argparse
import ctypes as C
import json
import os
from pathlib import Path
import re
import time

import numpy as np

WIDTH, HEIGHT = 640, 480
SHADER = Path(__file__).resolve().parents[2] / "Shaders/SdfPanel.shader"


def translate(source):
    """Deliberately narrow transformation of this shader's fragment functions."""
    start = source.index("            float2 QuadSize(")
    end = source.index("            ENDCG", start)
    uniforms = source[source.index("            float4 _Color,"):
                      source.index("            Varyings vert(")].strip()
    uniforms = re.sub(r"^\s*(float[234]? )", r"uniform \1", uniforms, flags=re.M)
    result = """#version 330 core
in vec2 uv;
in vec3 position;
in vec4 vertexTint;
out vec4 outputColor;
struct Varyings { vec2 uv; vec3 local; vec4 color; };
float saturate(float v) { return clamp(v,0.,1.); }
vec2 saturate(vec2 v) { return clamp(v,0.,1.); }
vec3 saturate(vec3 v) { return clamp(v,0.,1.); }
""" + uniforms + "\n" + source[start:end] + """
void main() {
    Varyings i;
    i.uv=uv; i.local=position; i.color=vertexTint;
    outputColor=frag(i);
}
"""
    for pattern, replacement in [
        (r"\bfloat([234])\b", r"vec\1"), (r"\bddx\b", "dFdx"),
        (r"\bddy\b", "dFdy"), (r"\blerp\b", "mix"),
        (r"\bfrac\b", "fract"), (r"UNITY_BRANCH|\[unroll\]", ""),
        (r"UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX\(i\);", ""),
        (r":SV_Target", ""),
    ]:
        result = re.sub(pattern, replacement, result)
    return (result.replace("if(abs(det)<1e-7)return 0;", "if(abs(det)<1e-7)return vec2(0);")
            .replace("vec4 c=0;", "vec4 c=vec4(0);")
            .replace("mix(1,i.color.rgb", "mix(vec3(1),i.color.rgb")
            .replace("mix(1,saturate(p-1)", "mix(vec3(1),saturate(p-1)")
            .replace("any(abs(_HSVShift.xyz)>1e-6)", "any(greaterThan(abs(_HSVShift.xyz),vec3(1e-6)))"))


VERTEX = """#version 330 core
out vec2 uv;
out vec3 position;
out vec4 vertexTint;
uniform vec4 tintInput, _Color;
uniform vec2 size, ext;
uniform float skew;
void main() {
    vertexTint=tintInput*_Color;
    uv=vec2(gl_VertexID&1,gl_VertexID>>1);
    vec2 p=(uv-.5)*2.;
    position=vec3((uv-.5)*size,0);
    gl_Position=vec4(p*ext,0,1.+skew*p.x);
}
"""


def function(lib, name, result, *args):
    f = getattr(lib, name)
    f.restype, f.argtypes = result, args
    return f


P, I, U, F, S = C.c_void_p, C.c_int, C.c_uint, C.c_float, C.c_char_p


class Renderer:
    def __init__(self, source):
        os.environ.setdefault("EGL_PLATFORM", "surfaceless")
        egl, self.gl_lib = C.CDLL("libEGL.so.1"), C.CDLL("libGL.so.1")
        display = function(egl, "eglGetDisplay", P, P)(None)
        major, minor = I(), I()
        assert function(egl, "eglInitialize", U, P, C.POINTER(I), C.POINTER(I))(
            display, C.byref(major), C.byref(minor))
        assert function(egl, "eglBindAPI", U, U)(0x30A2)  # OpenGL
        attrs = (I*13)(0x3033,1,0x3040,8,0x3024,8,0x3023,8,0x3022,8,0x3021,8,0x3038)
        config, count = P(), I()
        assert function(egl, "eglChooseConfig", U, P, C.POINTER(I), C.POINTER(P), I, C.POINTER(I))(
            display, attrs, C.byref(config), 1, C.byref(count)) and count.value
        surface = function(egl, "eglCreatePbufferSurface", P, P, P, C.POINTER(I))(
            display, config, (I*5)(0x3057,WIDTH,0x3056,HEIGHT,0x3038))
        context = function(egl, "eglCreateContext", P, P, P, P, C.POINTER(I))(
            display, config, None, (I*5)(0x3098,3,0x30FB,3,0x3038))
        assert function(egl, "eglMakeCurrent", U, P, P, P, P)(display, surface, surface, context)
        print(self.gl("GetString", S, U)(0x1F01).decode())
        vertex = self.shader(0x8B31, VERTEX)
        self.programs = {}
        for tier in ("FULL", "FLAT", "ROUNDED"):
            fragment = source if tier == "FULL" else source.replace(
                "#version 330 core", "#version 330 core\n#define DUI_SDF_" + tier, 1)
            program = self.gl("CreateProgram", U)()
            attach = self.gl("AttachShader", None, U, U)
            attach(program, vertex)
            attach(program, self.shader(0x8B30, fragment))
            self.gl("LinkProgram", None, U)(program)
            ok, log = I(), C.create_string_buffer(4096)
            self.gl("GetProgramiv", None, U, U, C.POINTER(I))(program, 0x8B82, C.byref(ok))
            self.gl("GetProgramInfoLog", None, U, I, P, P)(program, 4096, None, log)
            assert ok.value, log.value.decode()
            self.programs[tier] = program
        vao = U()
        self.gl("GenVertexArrays", None, I, C.POINTER(U))(1, C.byref(vao))
        self.gl("BindVertexArray", None, U)(vao)
        self.gl("Viewport", None, I, I, I, I)(0, 0, WIDTH, HEIGHT)
        self.uniform = {n: self.gl("Uniform"+str(n)+"f", None, I, *([F]*n)) for n in range(1,5)}
        self.draw = self.gl("DrawArrays", None, U, I, I)
        self.finish = self.gl("Finish", None)

    def gl(self, name, result, *args):
        return function(self.gl_lib, "gl"+name, result, *args)

    def shader(self, kind, source):
        shader = self.gl("CreateShader", U, U)(kind)
        encoded = S(source.encode())
        self.gl("ShaderSource", None, U, I, C.POINTER(S), P)(shader, 1, C.byref(encoded), None)
        self.gl("CompileShader", None, U)(shader)
        ok, log = I(), C.create_string_buffer(4096)
        self.gl("GetShaderiv", None, U, U, C.POINTER(I))(shader, 0x8B81, C.byref(ok))
        self.gl("GetShaderInfoLog", None, U, I, P, P)(shader, 4096, None, log)
        assert ok.value, log.value.decode()
        return shader

    def setup(self, tier, params):
        program = self.programs[tier]
        self.gl("UseProgram", None, U)(program)
        location = self.gl("GetUniformLocation", I, U, S)
        # Reset all uniforms that can vary in our recipes before every draw.
        for name, value in (DEFAULTS | params).items():
            loc = location(program, name.encode())
            values = value if isinstance(value, tuple) else (value,)
            if loc >= 0:
                self.uniform[len(values)](loc, *values)

    def render(self, tier, params):
        self.setup(tier, params)
        self.gl("ClearColor", None, F, F, F, F)(0,0,0,0)
        self.gl("Clear", None, U)(0x4000)
        self.draw(5, 0, 4)  # triangle strip
        self.finish()
        pixels = np.zeros((HEIGHT, WIDTH, 4), np.uint8)
        self.gl("ReadPixels", None, I, I, I, I, U, U, P)(
            0, 0, WIDTH, HEIGHT, 0x1908, 0x1401, pixels.ctypes.data)
        return pixels

    def benchmark(self, tier, params):
        self.setup(tier, params)
        self.draw(5,0,4)
        self.finish()
        samples = []
        for _ in range(5):
            start = time.perf_counter()
            for _ in range(80):
                self.draw(5,0,4)
            self.finish()
            samples.append((time.perf_counter()-start)*1000/80)
        return float(np.median(samples))


BASE = {"_Color":(1,1,1,1), "_Fill":(1,1,1,1), "tintInput":(.32,.50,.72,.83),
        "size":(180,80), "ext":(.84,.54), "skew":0.0}
FLAT = {}
ROUNDED = {"_Radii":(5,18,6,12)}
DECOR = {"_Radii":(10,10,10,10), "_StopCount":3, "_Stops":(0,.5,1,1),
         "_Stop0":(.52,.43,.28,1), "_Stop1":(.18,.15,.11,1), "_Stop2":(.08,.09,.11,1),
         "_GradientDir":(0,-1,0,0), "_Border1Color":(.84,.76,.54,1),
         "_Border2Color":(.31,.28,.20,1), "_BorderWidths":(1.5,2,0,0),
         "_Shadow1Color":(0,0,0,.53), "_Shadow1":(0,-3,6,0),
         "_Shadow2Color":(0,0,0,.4), "_Shadow2":(0,2,5,0),
         "_HighlightColor":(1,.94,.78,.4), "_Highlight":(0,-2,3,0),
         "_RadialColor":(1,1,1,.13), "_Radial":(.25,.8,.8,.6),
         "_RadialSoftness":.15, "_ColorAffectInner":.2, "tintInput":(1,1,1,1)}
DEFAULTS = {key: tuple(0 for _ in value) if isinstance(value, tuple) else 0
            for key, value in (DECOR | ROUNDED | BASE).items()} | BASE | {"_CornerType":0}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--shader", type=Path, default=SHADER)
    args = parser.parse_args()
    renderer = Renderer(translate(args.shader.read_text()))
    results = []
    for tier, recipe in (("FLAT", FLAT), ("ROUNDED", ROUNDED)):
        for size in ((180,80),(52,130),(360,45)):
            for skew in (0,.22):
                params = recipe | {"size":size, "skew":skew}
                full = renderer.render("FULL", params)
                fast = renderer.render(tier, params)
                diff = np.abs(full.astype(int)-fast.astype(int))
                # The flat tier intentionally uses hardware raster edges instead
                # of the full shader's inward SDF ramp. Compare an interior ROI.
                region = diff[150:330,100:540] if tier == "FLAT" else diff
                peak = int(region.max())
                assert peak <= 1, (tier,size,skew,peak)
                results.append({"tier":tier,"size":size,"skew":skew,
                                "compared_max":peak,"whole_image_max":int(diff.max())})
    print(json.dumps(results, indent=2))
    full = renderer.render("FULL", DECOR)
    half = renderer.render("FULL", DECOR | {"tintInput":(1,1,1,.5)})
    error = float(np.max(np.abs(half.astype(float)-full.astype(float)*.5)))
    assert error <= 1, error
    print("Premultiplied half-opacity maximum byte error:",error)
    for tier, recipe in (("FLAT",FLAT),("ROUNDED",ROUNDED)):
        for selected in ("FULL",tier):
            print(tier, selected, "ms/draw (software only):",renderer.benchmark(selected, recipe))


if __name__ == "__main__":
    main()
