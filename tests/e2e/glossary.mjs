/**
 * The glossary page lists every term the server defines, filters by what is typed, carries the filter in the
 * address, and deep-links a term by its anchor. The studio bar reads Maps, Generator, Library, Rules, Glossary
 * and the shortcuts and design icons sit at its right.
 */

import { openBrowser, newPage, clearFaults, Checks, api, BASE } from "./lib/harness.mjs";

const checks = new Checks("glossary");
const browser = await openBrowser();
const page = await newPage(browser);

checks.section("the page lists every term");
clearFaults(page);
await page.goto(`${BASE}/glossary`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector(".glossary-term", { timeout: 20000 });
const served = (await api("/glossary")).length;
const listed = await page.locator(".glossary-term").count();
checks.add("every term the server answers is listed", listed === served, `${listed} of ${served}`);

checks.section("a search filters by word and definition, and lives in the address");
await page.fill('input[type="search"]', "hub");
await page.waitForFunction(() => document.querySelectorAll(".glossary-term").length < 20, null, { timeout: 10000 });
const filtered = await page.locator(".glossary-term").count();
checks.add("typing narrows the list", filtered > 0 && filtered < listed, `${filtered} of ${listed}`);
checks.add("and the address carries ?q=", new URL(page.url()).searchParams.get("q") === "hub", page.url());
checks.add("the hub entry is among them", (await page.locator("#hub").count()) === 1);
await page.fill('input[type="search"]', "zzzz-no-such-word");
await page.waitForSelector(".empty-state", { timeout: 10000 });
checks.add("a word nothing matches says so", (await page.locator(".glossary-term").count()) === 0);

checks.section("an address with ?q= opens filtered");
await page.goto(`${BASE}/glossary?q=hub`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector(".glossary-term", { timeout: 20000 });
checks.add("the search box holds it", (await page.inputValue('input[type="search"]')) === "hub");
checks.add("and the list is narrowed", (await page.locator(".glossary-term").count()) < listed);

checks.section("A to Z, with every retired name filed in its own place");
await page.goto(`${BASE}/glossary`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector(".glossary-az", { timeout: 20000 });
checks.add("the letter bar holds A to Z and #", (await page.locator(".glossary-az-letter").count()) === 27);
checks.add("a letter with no word is shown but cannot be followed",
  (await page.locator(".glossary-az-letter--empty[aria-disabled='true']").count()) >= 1);
const see = page.locator(".glossary-see", { hasText: "board" });
checks.add("a retired name is filed under its own letter", (await see.count()) === 1);
checks.add("and points at the term that replaced it", ((await see.locator("a").getAttribute("href")) ?? "").endsWith("#layout"));

checks.section("by group");
await page.click('button:has-text("By group")');
await page.waitForSelector("#group-paint", { timeout: 10000 });
checks.add("the address carries it", new URL(page.url()).searchParams.get("by") === "group", page.url());
checks.add("every term is listed under a group", (await page.locator(".glossary-letter .glossary-term").count()) === served);
checks.add("there are eleven groups", (await page.locator(".glossary-letter").count()) === 11);
const wide = page.viewportSize();
// A jump lands below the sticky search and chips, not under them.
const clears = (selector) => page.evaluate((target) => {
  const bar = document.querySelector(".glossary-tools").getBoundingClientRect().bottom;
  const top = document.querySelector(target).getBoundingClientRect().top;
  return { ok: top >= bar - 1, at: `${Math.round(top)} under a bar ending at ${Math.round(bar)}` };
}, selector);
for (const [name, anchor] of [["a group", "group-paint"], ["a word", "hub"]]) {
  await page.goto(`${BASE}/glossary?by=group#${anchor}`, { waitUntil: "networkidle", timeout: 30000 });
  await page.waitForSelector(`#${anchor}`, { timeout: 20000 });
  await page.waitForTimeout(600);
  const found = await clears(`#${anchor}`);
  checks.add(`a jump to ${name} by group shows it`, found.ok, found.at);
}
await page.setViewportSize({ width: 700, height: 800 });
await page.goto(`${BASE}/glossary?by=group#group-paint`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector("#group-paint", { timeout: 20000 });
await page.waitForTimeout(600);
const narrow = await clears("#group-paint");
checks.add("and in a narrow window", narrow.ok, narrow.at);
await page.setViewportSize(wide);
await page.goto(`${BASE}/glossary?by=group#hub`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector("#hub", { timeout: 20000 });
await page.click("#hub .glossary-related");
await page.waitForTimeout(600);
checks.add("a See also link keeps the order", new URL(page.url()).searchParams.get("by") === "group", page.url());
await page.screenshot({ path: "/tmp/glossary-group.png" });
await page.click('button:has-text("A to Z")');
await page.waitForSelector("#letter-A", { timeout: 10000 });

for (const anchor of ["letter-P", "hub"]) {
  await page.goto(`${BASE}/glossary#${anchor}`, { waitUntil: "networkidle", timeout: 30000 });
  await page.waitForSelector(`#${anchor}`, { timeout: 20000 });
  await page.waitForTimeout(600);
  const found = await clears(`#${anchor}`);
  checks.add(`a jump to ${anchor} from A to Z shows it`, found.ok, found.at);
}
await page.goto(`${BASE}/glossary`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector(".glossary-az", { timeout: 20000 });

checks.section("a search ranks a name above a meaning");
await page.fill('input[type="search"]', "wool");
await page.waitForFunction(() => document.querySelector(".glossary-az") === null, null, { timeout: 10000 });
const first = (await page.locator(".glossary-term-name").first().textContent())?.trim() ?? "";
checks.add("the first word found has the search in its name", /wool/i.test(first), first);
checks.add("the match is marked", (await page.locator("mark.glossary-match").count()) > 0);

checks.section("a link to a word lands even through a search that hides it");
await page.goto(`${BASE}/glossary?q=zzzz-no-such-word#hub`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector("#hub.glossary-term--target", { timeout: 20000 });
checks.add("the search is cleared and the entry shown", !new URL(page.url()).searchParams.has("q"), page.url());

checks.section("an anchor opens on its term");
await page.goto(`${BASE}/glossary#hub`, { waitUntil: "networkidle", timeout: 30000 });
await page.waitForSelector("#hub.glossary-term--target", { timeout: 20000 });
checks.add("the entry is marked", true);

checks.section("the studio bar");
const links = (await page.locator(".app-nav-link").allTextContents()).map((text) => text.trim());
checks.add("it reads Maps, Generator, Library, Rules, Glossary", links.join(", ") === "Maps, Generator, Library, Rules, Glossary", links.join(", "));
checks.add("Glossary is lit on its own page",
  ((await page.locator(".app-nav-link", { hasText: "Glossary" }).getAttribute("class")) ?? "").includes("app-nav-link--active"));
checks.add("no divider stands in it", (await page.locator(".app-nav-divider").count()) === 0);
for (const label of ["Show keyboard shortcuts", "Open the design reference"]) {
  checks.add(`${label} is an icon at the right`, (await page.locator(`.app-nav-tools [aria-label^="${label}"]`).count()) === 1);
}
checks.add("the footer no longer carries them", (await page.locator(".app-footer-link", { hasText: /Keyboard|Design/ }).count()) === 0);
await page.click('.app-nav-tools [aria-label="Show keyboard shortcuts"]');
await page.waitForFunction(() => /Keyboard|shortcut/i.test(document.body.textContent), null, { timeout: 5000 });
await page.keyboard.press("Escape");

checks.section("the studio bar's Search finds terms and rules, and opens them");
await page.goto(`${BASE}/maps`, { waitUntil: "networkidle", timeout: 30000 });
await page.click(".app-nav-search");
await page.fill(".keys-search-input", "hub");
const term = page.locator(".keys-item--found", { has: page.locator(".keys-item-group", { hasText: "Glossary" }) })
  .filter({ has: page.locator(".keys-item-label", { hasText: /^hub$/ }) });
await term.first().waitFor({ timeout: 10000 });
checks.add("a glossary term is found by its name", (await term.count()) === 1);
await term.first().click();
await page.waitForSelector("#hub.glossary-term--target", { timeout: 20000 });
checks.add("and opens at its entry", new URL(page.url()).hash === "#hub", page.url());
const { rule: ruleId, name: ruleName } = (await api("/rules"))[0];
await page.click(".app-nav-search");
await page.fill(".keys-search-input", ruleId);
const rule = page.locator(".keys-item--found", { has: page.locator(".keys-item-group", { hasText: "Rule" }) })
  .filter({ has: page.locator(".keys-item-label", { hasText: ruleName }) });
await rule.first().waitFor({ timeout: 10000 });
await rule.first().click();
await page.waitForURL((url) => url.pathname.endsWith("/rules") && url.searchParams.get("rule") === ruleName, { timeout: 20000 });
checks.add(`a rule is found by its id and opens on the rules page`, true, ruleId);

checks.add("the glossary is clean", page.faults.length === 0, page.faults.slice(0, 3).join(" | "));
checks.finish();
await browser.close();
