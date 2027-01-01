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

export function checkRelease(manifests) {
    const errors = [];
    const version = manifests[names[0]]?.version;
    if (!/^0\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(version ?? ""))
        errors.push("Base package must use ordinary 0.x.x SemVer.");
    for (const name of names) {
        const manifest = manifests[name];
        if (!manifest) { errors.push("Missing manifest: " + name); continue; }
        if (manifest.name !== name) errors.push(name + ": incorrect package name");
        if (manifest.version !== version) errors.push(name + ": version differs from base");
        if (name !== names[0] && manifest.dependencies?.[names[0]] !== version)
            errors.push(name + ": missing or incorrect base package pin");
        for (const [dependency, pin] of Object.entries(manifest.dependencies ?? {}))
            if (names.includes(dependency) && pin !== version)
                errors.push(name + ": incorrect internal pin " + dependency + " = " + pin);
    }
    return { version, errors };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const read = relative => fs.readFileSync(path.join(root, relative), "utf8");
    const manifests = Object.fromEntries(names.map(name => [name, JSON.parse(read(name + "/package.json"))]));
    const { version, errors } = checkRelease(manifests);
    if (errors.length) {
        console.error(errors.join("\n"));
        process.exitCode = 1;
    } else console.log("Four synchronized packages and internal dependency pins: " + version);
}
