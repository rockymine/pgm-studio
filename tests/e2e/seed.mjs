/**
 * Seed the fixtures the specs need, and write them to `.tmp/e2e-seed.json`.
 *
 * Every fixture comes from the **composer**: `e2e.sh` composes the board library the feed reads, a map is made
 * of its first card the way the generator makes one, and the layout and intent that map stores are what the
 * other maps are drawn from — a real board with a spawn, a wool, a hub and a frontline at one height, so the
 * pages under test render something representative instead of two rectangles.
 *
 * Three maps, one per progress the routes need, and a composed one:
 *   sketch    — a draft carrying the composed layout and intent   → /maps/{slug}/sketch
 *   configure — that layout finished into world geometry         → /maps/{slug}/configure
 *   composed  — a map the generator made of a library board      → /maps/{slug}/sketch
 */

import { mkdir, writeFile } from "node:fs/promises";
import { api, BASE, TMP_DIR } from "./lib/harness.mjs";

const REQUEST = "players=12&symmetry=rot_180&count=1";

/**
 * A map made of the first card the feed shows. The descriptor is taken from a browsed card rather than written
 * out here: it carries the composer's own version and schema, and a hand-built one goes stale the next time
 * either moves. Browsing first is also what the studio does, so the seed exercises the path a user takes.
 */
async function composedMap() {
  const { cards } = await api(`/compose?${REQUEST}`);
  if (!cards?.length) throw new Error(`/compose?${REQUEST} returned no cards to make a map of`);
  const { slug } = await api("/compose/map", { method: "POST", body: cards[0].descriptor });
  return { slug, descriptor: cards[0].descriptor };
}

async function main() {
  console.log(`seeding against ${BASE}`);

  // 1. a map the generator made of a library board, and the layout and intent it stores — the layout as the
  //    sketch reads it, rooms drawn in, which is the shape a PUT takes back
  const composed = await composedMap();
  console.log(`  composed   ${composed.slug}`);
  const layout = await api(`/map/${composed.slug}/sketch`);
  const stored = await api(`/map/${composed.slug}/intent`);
  // A finished map names its author: Configure unlocks every phase past Identity only once one is stated,
  // and a name with a space in it is a pseudonym, so no Mojang lookup is asked.
  const intent = { ...stored, meta: { ...stored.meta, authors: [{ name: "E2E fixture" }] } };

  // 2. that board carried all the way to world geometry
  const { slug: carried } = await api("/sketch", { method: "POST", body: { name: "E2E configure" } });
  await api(`/map/${carried}/sketch`, { method: "PUT", body: layout });
  await api(`/map/${carried}/intent`, { method: "PUT", body: intent });
  const finished = await api(`/map/${carried}/sketch/finish`, { method: "POST" });
  console.log(`  configure  ${finished.slug} (finished to world geometry)`);

  // 3. a draft at sketch that still holds its layout, so the Sketch tool opens on real content — and its
  //    intent, which is where its rooms are drawn from
  const draft = await api("/sketch", { method: "POST", body: { name: "E2E sketch draft" } });
  await api(`/map/${draft.slug}/sketch`, { method: "PUT", body: layout });
  await api(`/map/${draft.slug}/intent`, { method: "PUT", body: intent });
  console.log(`  sketch     ${draft.slug}`);

  const seed = {
    base: BASE,
    descriptor: composed.descriptor,
    sketchSlug: draft.slug,
    mapSlug: finished.slug,
    composedSlug: composed.slug,
    layout,
    intent,
  };

  const dir = TMP_DIR;
  await mkdir(dir, { recursive: true });
  const file = process.env.E2E_SEED ?? `${dir}e2e-seed.json`;
  await writeFile(file, JSON.stringify(seed, null, 2));
  console.log(`  → ${file}`);
}

await main();
