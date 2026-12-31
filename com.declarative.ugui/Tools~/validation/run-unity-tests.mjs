// SPDX-License-Identifier: MPL-2.0
// Run against a dedicated, already configured and licensed Unity test project.
// Never modify project packages, import TMP resources, activate a license or publish logs.
import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";

const [editor, projectArg, mode = "EditMode", resultArg] = process.argv.slice(2);
if (!editor || !projectArg || !["EditMode", "PlayMode", "both"].includes(mode)) {
    console.error("Usage: node run-unity-tests.mjs <Unity executable> <project folder> [EditMode|PlayMode|both] [results folder]");
    process.exit(2);
}
const project = path.resolve(projectArg);
const version = fs.readFileSync(path.join(project, "ProjectSettings/ProjectVersion.txt"), "utf8");
if (!/^m_EditorVersion: 2022\.3\./m.test(version))
    throw Error("Use a Unity 2022.3 test project.");
const manifest = JSON.parse(fs.readFileSync(path.join(project, "Packages/manifest.json"), "utf8"));
if (!manifest.testables?.includes("com.declarative.ugui"))
    throw Error("Add com.declarative.ugui and each installed integration to the project's testables.");
for (const name of Object.keys(manifest.dependencies ?? {}))
    if (name.startsWith("com.declarative.ugui.") && !manifest.testables.includes(name))
        throw Error("Missing testables entry: " + name);
const stamp = new Date().toISOString().replace(/[:.]/g, "-");
const output = path.resolve(resultArg ?? path.join(project, "Logs", "DuiTests", stamp));
fs.mkdirSync(output, { recursive: true });
const platforms = mode === "both" ? ["EditMode", "PlayMode"] : [mode];
let failed = false;
for (const platform of platforms) {
    const xml = path.join(output, platform + ".xml"), log = path.join(output, platform + ".log");
    // Never mistake results from a prior run for new execution.
    if (fs.existsSync(xml) || fs.existsSync(log)) throw Error("Results already exist: " + output);
    const run = spawnSync(editor, ["-batchmode", "-projectPath", project, "-runTests",
        "-testPlatform", platform, "-testResults", xml, "-logFile", log], { stdio: "inherit" });
    if (run.error) throw run.error;
    const result = fs.existsSync(xml) ? fs.readFileSync(xml, "utf8").match(/<test-run\b[^>]*>/)?.[0] : null;
    const count = Number(result?.match(/\btotal="(\d+)"/)?.[1] ?? 0);
    const passed = run.status === 0 && count > 0 && /\bresult="Passed"/.test(result ?? "");
    console.log(platform + ": " + (passed ? "PASS" : "FAIL / incomplete") + " (" + count + " tests); " + log);
    if (!passed) failed = true;
}
process.exitCode = failed ? 1 : 0;
