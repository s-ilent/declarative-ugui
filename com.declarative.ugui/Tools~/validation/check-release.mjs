// SPDX-License-Identifier: MPL-2.0
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../../../", import.meta.url));
const names = [
    "com.declarative.ugui",
    "com.declarative.ugui.vrchat",
    "com.declarative.ugui.managed",
    "com.declarative.ugui.litmotion"
];

export function checkRelease(manifests, changelog, readme, guide) {
    const errors = [];
    const version = manifests[names[0]]?.version;
    if (!/^0\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(version ?? ""))
        errors.push("Base package must use ordinary 0.x.x SemVer.");
    for (const name of names) {
        const manifest = manifests[name];
        if (!manifest) { errors.push("Missing manifest: " + name); continue; }
        if (manifest.name !== name) errors.push(name + ": incorrect package name");
        if (manifest.version !== version) errors.push(name + ": version differs from base");
        if (manifest.author?.name !== "Silent") errors.push(name + ": package author must be Silent");
        if (name !== names[0] && manifest.dependencies?.[names[0]] !== version)
            errors.push(name + ": missing or incorrect base package pin");
        for (const [dependency, pin] of Object.entries(manifest.dependencies ?? {}))
            if (names.includes(dependency) && pin !== version)
                errors.push(name + ": incorrect internal pin " + dependency + " = " + pin);
    }
    const releases = [...changelog.matchAll(/^## (0\.\d+\.\d+)(?=\s|$)/gm)].map(m => m[1]);
    if (releases[0] !== version) errors.push("Latest changelog version does not match " + version);
    if (new Set(releases).size !== releases.length) errors.push("Duplicate SemVer release heading");
    if (!readme.includes("current coordinated package version is **" + version + "**"))
        errors.push("Root README package version is stale.");
    if (!guide.includes("currently " + version + ")"))
        errors.push("Getting-started package version is stale.");
    return { version, errors };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const read = relative => fs.readFileSync(path.join(root, relative), "utf8");
    const manifests = Object.fromEntries(names.map(name => [name, JSON.parse(read(name + "/package.json"))]));
    const { version, errors } = checkRelease(manifests, read("CHANGELOG.md"), read("README.md"),
        read(names[0] + "/Documentation~/User/Getting-started.md"));
    if (errors.length) {
        console.error(errors.join("\n"));
        process.exitCode = 1;
    } else console.log("Four synchronized packages, internal pins and current docs: " + version);
}
