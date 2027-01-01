// SPDX-License-Identifier: MPL-2.0
import test from "node:test";
import assert from "node:assert/strict";
import { checkRelease } from "./check-release.mjs";

const base = "com.declarative.ugui";
const names = [base, base + ".vrchat", base + ".managed", base + ".litmotion"];
function fixture() {
    return Object.fromEntries(names.map(name => [name, { name, version: "0.4.1",
        dependencies: name === base ? {} : { [base]: "0.4.1" } }]));
}
test("matching package versions and dependency pins", () => {
    assert.deepEqual(checkRelease(fixture()), {version: "0.4.1", errors: []});
});
test("rejects stale internal pins and mismatched package versions", () => {
    const f = fixture();
    f[names[1]].dependencies[base] = "0.4.0";
    f[names[2]].version = "0.4.2";
    const errors = checkRelease(f).errors;
    assert.ok(errors.some(e => e.includes("incorrect base package pin")));
    assert.ok(errors.some(e => e.includes("version differs")));
});
test("rejects preview versions and missing integrations", () => {
    const f = fixture();
    f[base].version = "0.4.1-preview.1";
    delete f[names[3]];
    const errors = checkRelease(f).errors;
    assert.ok(errors.some(e => e.includes("SemVer")));
    assert.ok(errors.some(e => e.includes("Missing manifest")));
});
