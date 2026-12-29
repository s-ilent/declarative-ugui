#!/usr/bin/env python3
# SPDX-License-Identifier: MPL-2.0
"""Extract the checked-in SdfPanel fragment for the user's offline Radeon lab.

No compiler binaries are distributed here. Standalone DXC/SPIR-V/LLPC output
is NOT the Unity/D3D pipeline, and static cost weights are not GPU cycles.
"""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import textwrap

SHADER = Path(__file__).resolve().parents[2] / "Shaders/SdfPanel.shader"
TIERS = {
    "full": [],
    "flat": ["DUI_SDF_FLAT"],
    "rounded": ["DUI_SDF_ROUNDED"],
    "circular": ["DUI_SDF_CIRCULAR"],
    "morph": ["DUI_SDF_MORPH"],
    "morph-circular": ["DUI_SDF_MORPH", "DUI_SDF_CIRCULAR"],
    "shadow": ["DUI_SDF_SHADOW"],
    "shadow-circular": ["DUI_SDF_SHADOW", "DUI_SDF_CIRCULAR"],
    "surface-circular": ["DUI_SDF_SURFACE_CIRCULAR", "DUI_SDF_CIRCULAR"],
}
TARGETS = ("gfx1100", "gfx1151", "gfx1201")


def extract(source):
    uniforms = source[source.index("            float4 _Color,"):
                      source.index("            Varyings vert(")]
    functions = source[source.index("            float2 QuadSize("):
                       source.index("            ENDCG")]
    return """// Standalone fragment boundary; extracted from SdfPanel.shader.
#define UNITY_BRANCH [branch]
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i)
struct Varyings {
    float4 vertex : SV_POSITION;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    float3 local : TEXCOORD1;
#ifdef UNITY_UI_CLIP_RECT
    float4 mask : TEXCOORD2;
#endif
};
""" + textwrap.dedent(uniforms) + "\n" + textwrap.dedent(functions)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--lab", required=True, type=Path,
                        help="Extracted v13 offline analysis lab directory containing analyze.py")
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--shader", type=Path, default=SHADER)
    args = parser.parse_args()
    lab, out = args.lab.resolve(), args.out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    shader = out / "panel.frag.hlsl"
    shader.write_text(extract(args.shader.read_text()))
    results = []
    for target in TARGETS:
        for tier, defines in TIERS.items():
            for clipping in (False, True):
                name = tier + ("-clip" if clipping else "")
                destination = out / target / name
                enabled = defines + (["UNITY_UI_CLIP_RECT", "UNITY_UI_ALPHACLIP"] if clipping else [])
                cmd = [sys.executable, str(lab / "analyze.py"), str(shader),
                       "--entry", "frag", "--target", target, "--out", str(destination),
                       "--frontend", "dxc", "--profile", "ps_6_2", "--enable-16bit-types"]
                for define in enabled:
                    cmd += ["-D", define + "=1"]
                subprocess.run(cmd, cwd=lab, stdout=subprocess.DEVNULL, check=True, timeout=120)
                report = json.loads((destination / "report.json").read_text())
                cost = report["cost_summary"]
                row = {
                    "target": target, "variant": name, "wave": report["wave_size"],
                    "lines": report["static_instruction_lines"],
                    "vgpr": report["compiler_vgpr_count"], "sgpr": report["compiler_sgpr_count"],
                    "scratch": report["scratch_bytes"],
                    "nonmemory_weight": cost["nonmemory_weight_sum_not_cycles"],
                    "unknown_opcodes": cost["unknown_opcodes"],
                    "branches": cost["classes"].get("branch", 0),
                    "spirv_sha256": report["frontend"]["spirv"]["sha256"],
                }
                results.append(row)
                print(json.dumps(row))
    (out / "summary.json").write_text(json.dumps(results, indent=2) + "\n")


if __name__ == "__main__":
    main()
