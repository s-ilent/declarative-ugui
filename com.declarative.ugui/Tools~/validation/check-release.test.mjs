// SPDX-License-Identifier: MPL-2.0
import test from "node:test";
import assert from "node:assert/strict";
import { checkRelease } from "./check-release.mjs";

const base = "com.declarative.ugui";
const names = [base, base + ".vrchat", base + ".managed", base + ".litmotion"];
function fixture() {
    return [
        Object.fromEntries(names.map(name => [name, { name, version: "0.4.1", author: { name: "Silent" },
            dependencies: name === base ? {} : { [base]: "0.4.1" } }])),
        "# Changelog\n\n## Unreleased\n\n## 0.4.1\n\n## 0.4.0\n",
        "The current coordinated package version is **0.4.1**.",
        "Use matching packages (currently 0.4.1)."
    ];
}
test("matching release and historical headings", () => {
    assert.deepEqual(checkRelease(...fixture()), {version: "0.4.1", errors: []});
});
test("rejects stale internal pins and mismatched package versions", () => {
    const f = fixture();
    f[0][names[1]].dependencies[base] = "0.4.0";
    f[0][names[2]].version = "0.4.2";
    const errors = checkRelease(...f).errors;
    assert.ok(errors.some(e => e.includes("incorrect base package pin")));
    assert.ok(errors.some(e => e.includes("version differs")));
});
test("rejects duplicate releases and stale current documentation", () => {
    const f = fixture();
    f[1] += "\n## 0.4.1\n";
    f[2] = f[2].replace("0.4.1", "0.4.0");
    assert.ok(checkRelease(...f).errors.some(e => e.includes("Duplicate")));
    assert.ok(checkRelease(...f).errors.some(e => e.includes("README")));
});
test("rejects preview versions and missing integrations", () => {
    const f = fixture();
    f[0][base].version = "0.4.1-preview.1";
    delete f[0][names[3]];
    const errors = checkRelease(...f).errors;
    assert.ok(errors.some(e => e.includes("SemVer")));
    assert.ok(errors.some(e => e.includes("Missing manifest")));
});

test("rejects missing or inconsistent package author", () => {
    const f = fixture();
    f[0][names[1]].author.name = "Armagan";
    delete f[0][names[2]].author;
    const errors = checkRelease(...f).errors;
    assert.equal(errors.filter(e => e.includes("package author must be Silent")).length, 2);
});
