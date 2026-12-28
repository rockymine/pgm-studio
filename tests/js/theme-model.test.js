import { test } from "node:test";
import assert from "node:assert/strict";

import { defaultThemeJson, uniqueScopeId }
  from "../../src/PgmStudio.Client/wwwroot/js/studio/theme/theme-model.js";

test("a fresh theme is one rule that lays stone everywhere", () => {
  assert.deepEqual(defaultThemeJson(), { paint: [{ id: "fill", material: { kind: "solid", id: 1 } }] });
});

test("each call answers a fresh object, so editing one theme cannot move another", () => {
  const first = defaultThemeJson();
  first.paint[0].material.id = 24;
  assert.equal(defaultThemeJson().paint[0].material.id, 1);
});

// ── the id uniquifier the registry names themes through ───────────────────────
test("a name is slugged, and a taken slug is numbered rather than replaced", () => {
  assert.equal(uniqueScopeId([], "Ash Fall"), "ash-fall");
  assert.equal(uniqueScopeId(["ash-fall"], "Ash Fall"), "ash-fall-2");
  assert.equal(uniqueScopeId(["ash-fall", "ash-fall-2"], "ash fall"), "ash-fall-3");
});

test("a name with nothing sluggable in it still yields an id", () => {
  assert.equal(uniqueScopeId([], "   "), "scope");
  assert.equal(uniqueScopeId([], "!!!"), "scope");
  assert.equal(uniqueScopeId(["scope"], ""), "scope-2");
});
