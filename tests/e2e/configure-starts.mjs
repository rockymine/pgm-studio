/**
 * The Configure wizard's "everyone alone": the Teams step takes the teams and their spawns away, and the Spawns
 * step then adds and takes away starting points, which the stored intent holds with no team beside them.
 */

import { openBrowser, newPage, clearFaults, Checks, readSeed, api, worldAimer, BASE } from "./lib/harness.mjs";

const seed = await readSeed();
const checks = new Checks("configure · starting points");
const browser = await openBrowser();
const page = await newPage(browser);

const intent = await api(`/map/${seed.mapSlug}/intent`);
await api(`/map/${seed.mapSlug}/intent`, {
  method: "PUT",
  body: {
    ...intent,
    meta: { ...intent.meta, authors: [{ name: "Notch" }] },
    symmetry: { mode: "rot_180", centerX: 0, centerZ: 0 },
  },
});

const stored = async (holds) => {
  for (let tries = 0; tries < 40; tries++) {
    const now = await api(`/map/${seed.mapSlug}/intent`);
    if (holds(now)) return now;
    await page.waitForTimeout(500);
  }
  return api(`/map/${seed.mapSlug}/intent`);
};

clearFaults(page);
await page.goto(`${BASE}/maps/${seed.mapSlug}/configure`, { waitUntil: "networkidle", timeout: 30000 });
await page.click('.nav-btn:has(.nav-btn-caption:text-is("Teams"))');
checks.section("a map with wools keeps its teams");
const alone = page.locator('.filter-chip:text-is("Everyone alone")');
checks.add("everyone alone is off", await alone.isDisabled());
checks.add("and the step says why", (await page.textContent(".workspace")).includes("Delete the wools first"));

await api(`/map/${seed.mapSlug}/intent`, {
  method: "PUT",
  body: { ...(await api(`/map/${seed.mapSlug}/intent`)), wools: [] },
});
await page.reload({ waitUntil: "networkidle", timeout: 30000 });
await page.click('.nav-btn:has(.nav-btn-caption:text-is("Teams"))');
await alone.click();

checks.section("everyone alone takes the teams away");
let now = await stored((i) => Array.isArray(i.starts));
checks.add("the intent states starting points", Array.isArray(now.starts));
checks.add("and no team or spawn", !now.teams?.length && !now.spawns?.length,
  `${now.teams?.length ?? 0} teams · ${now.spawns?.length ?? 0} spawns`);

checks.section("the Spawns step adds and takes away starting points");
const regions = page.waitForResponse((r) => r.url().includes("/islands"), { timeout: 30000 });
await page.click(".nav-rail .nav-step:nth-child(2)");
await regions;
await page.waitForLoadState("networkidle", { timeout: 30000 });
// The northern island: the toolbar covers the foot of the canvas.
const island = intent.spawns.map((s) => s.point).sort((a, b) => a.z - b.z)[0];
await page.waitForSelector(".canvas-readout", { timeout: 20000 });
await page.waitForTimeout(1500);
const aim = await worldAimer(page, page.locator("canvas").first());
if (!aim) console.log(await page.locator("canvas").count(), await page.locator(".canvas-readout").allInnerTexts());
for (const [x, z] of [[island.x, island.z], [island.x + 4, island.z]]) {
  const at = aim(x, z);
  await page.mouse.click(at.x, at.y);
  await page.waitForTimeout(500);
}
now = await stored((i) => i.starts?.length === 2);
checks.add("each click adds one", now.starts?.length === 2, JSON.stringify(now.starts));
const rows = await page.locator(".panel-list .list-label").allInnerTexts();
checks.add("they are listed by number", rows.join(",").startsWith("Start 1,Start 2"), rows.join(" · "));

await page.click('button[title="Delete this starting point"], button:has-text("Delete this starting point")');
now = await stored((i) => i.starts?.length === 1);
checks.add("deleting takes one away", now.starts?.length === 1, JSON.stringify(now.starts));
checks.add("nothing raised", page.faults.filter((f) => !f.includes("/api/minecraft/")).length === 0, page.faults.join(" | "));

// Put the seed map back the way the other specs expect it.
await api(`/map/${seed.mapSlug}/intent`, { method: "PUT", body: intent });

await browser.close();
checks.finish();
