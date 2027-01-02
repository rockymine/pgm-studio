/**
 * The editor bar the Sketch and Configure tools share, and the chapter rail beside it: Maps / the map's name /
 * the tool, and at the right the state, the commands, a divider and Back/Next; the phase and its steps are the
 * rail's.
 *
 * What is held here is the shape of the bar and the rail rather than any tool's behaviour: the first crumb goes
 * to the unfiltered Maps list; the switcher lists the map's tools and links only the ones the map holds; its
 * label sits on the same baseline, in the same font, as the crumb's words; the bar names no phase; Sketch's
 * Download is an icon in the group Undo and Redo are in, with the divider between that group and Back; the rail
 * lists the open phase's steps under it and folds to its glyphs, remembered; below 960px the move is a foot
 * pinned to the window's bottom, the bar pinned to its top, and on a phone the foot's middle opens a sheet
 * drawing the rail; and nothing overflows sideways at phone width.
 */

import { openBrowser, newPage, clearFaults, Checks, readSeed, BASE } from "./lib/harness.mjs";

const seed = await readSeed();
const checks = new Checks("editor bar");
const browser = await openBrowser();
let page = await newPage(browser, { width: 1600, height: 1000 });
const wide = page;

const TOOLS = [
  ["sketch", `/maps/${seed.mapSlug}/sketch`],
  ["configure", `/maps/${seed.mapSlug}/configure`],
];

async function open(path) {
  clearFaults(page);
  await page.goto(`${BASE}${path}`, { waitUntil: "networkidle", timeout: 30000 });
  await page.waitForSelector(".editor-bar .editor-crumb-name", { timeout: 30000 });
  await page.waitForTimeout(300);
}

/** Where a piece of text sits: the top and bottom of its glyph box, the y of its baseline, and the font it is
 *  set in. The baseline is read off a zero-height inline-block, whose bottom edge rests on it. */
const measure = (selector) => page.evaluate((target) => {
  const el = document.querySelector(target);
  const walker = document.createTreeWalker(el, NodeFilter.SHOW_TEXT, { acceptNode: n => n.textContent.trim() ? 1 : 3 });
  const text = walker.nextNode();
  const range = document.createRange();
  range.selectNodeContents(text);
  const box = range.getBoundingClientRect();
  const holder = text.parentElement;
  const probe = document.createElement("span");
  probe.style.cssText = "display:inline-block;width:0;height:0;vertical-align:baseline";
  holder.appendChild(probe);
  const baseline = probe.getBoundingClientRect().bottom;
  probe.remove();
  const style = getComputedStyle(holder);
  return {
    top: box.top, bottom: box.bottom, baseline,
    font: [style.fontFamily, style.fontSize, style.fontWeight, style.lineHeight, style.letterSpacing].join("|"),
    text: text.textContent.trim(),
  };
}, selector);

const near = (a, b) => Math.abs(a - b) <= 0.5;

try {
  for (const [tool, path] of TOOLS) {
    checks.section(`${tool}: the crumb and the progress switcher`);
    await open(path);

    checks.add("the old topbar is gone", await page.locator(".topbar").count() === 0);
    const link = page.locator(".editor-crumb a").first();
    checks.add("the first crumb is Maps", (await link.textContent())?.trim() === "Maps");
    checks.add("and goes to the unfiltered list", new URL(await link.evaluate(el => el.href)).pathname === "/maps"
      && new URL(await link.evaluate(el => el.href)).search === "");
    const name = (await page.locator(".editor-crumb-name").textContent())?.trim() ?? "";
    checks.add("the map's name follows, as text", name.length > 0 && await page.locator(".editor-crumb-name a").count() === 0, name);
    const phase = (await page.locator(".nav-rail .nav-btn.active .nav-btn-caption").first().textContent())?.trim() ?? "?";
    checks.add("the bar names no phase; the rail does", !(await page.locator(".editor-bar").innerText()).includes(phase), phase);
    checks.add("the path is separated by slashes", (await page.locator(".editor-crumb-sep").allTextContents())
      .every(sep => sep.trim() === "/"));

    const word = { sketch: "Sketch", configure: "Configure" }[tool];
    checks.add("the switcher names the tool", (await page.locator(".editor-progress--button > span").textContent())?.trim() === word);
    checks.add("by its word alone", await page.locator(".editor-progress--button > span").count() === 1);

    // Alignment: the three crumb texts and the switcher's label share one baseline and one font.
    const maps = await measure(".editor-crumb-link");
    const title = await measure(".editor-crumb-name");
    const label = await measure(".editor-crumb .editor-progress--button > span");
    for (const [what, other] of [["the map's name", title], ["Maps", maps]]) {
      checks.add(`the switcher's label shares ${what}'s baseline`, near(label.baseline, other.baseline),
        `${label.baseline} vs ${other.baseline}`);
      checks.add(`and its text top`, near(label.top, other.top), `${label.top} vs ${other.top}`);
      checks.add(`and its text bottom`, near(label.bottom, other.bottom), `${label.bottom} vs ${other.bottom}`);
      checks.add(`and its font`, label.font === other.font, `${label.font} vs ${other.font}`);
    }

    // The menu.
    await page.click(".editor-progress--button");
    await page.waitForSelector(".editor-menu .editor-menu-item", { timeout: 10000 });
    await page.waitForFunction(() => !document.querySelector('.editor-menu [title^="Checking"]'), null, { timeout: 10000 });
    const items = await page.locator(".editor-menu .editor-menu-item").evaluateAll(els => els.map(el => ({
      text: el.textContent.trim(), disabled: el.getAttribute("aria-disabled") === "true",
      current: el.hasAttribute("aria-current"), href: el.getAttribute("href"),
    })));
    checks.add("it lists Sketch and Configure", items.map(item => item.text).join() === "Sketch,Configure",
      items.map(item => item.text).join());
    checks.add("the current tool is marked", items.filter(item => item.current).map(item => item.text).join() === word);
    for (const item of items.filter(entry => !entry.current && !entry.disabled))
      checks.add(`${item.text} links to this map's tool`, item.href === `maps/${seed.mapSlug}/${item.text.toLowerCase()}`, String(item.href));
    checks.add("a map holding both links the other", items.every(item => item.current || (!item.disabled && item.href)),
      JSON.stringify(items));
    await page.keyboard.press("Escape").catch(() => {});
    await page.click(".editor-menu-scrim");
  }

  checks.section("a sketch that holds only a sketch leaves the other tools disabled");
  await open(`/maps/${seed.sketchSlug}/sketch`);
  await page.click(".editor-progress--button");
  await page.waitForFunction(() => !document.querySelector('.editor-menu [title^="Checking"]'), null, { timeout: 10000 });
  const draft = await page.locator(".editor-menu .editor-menu-item").evaluateAll(els => els.map(el =>
    `${el.textContent.trim()}:${el.getAttribute("aria-disabled") === "true" ? "off" : "on"}`));
  checks.add("Configure is off, Sketch is on", draft.join() === "Sketch:on,Configure:off", draft.join());
  await page.click(".editor-menu-scrim");

  checks.section("sketch: undo, redo and download are one group, apart from Back and Next");
  await open(`/maps/${seed.sketchSlug}/sketch`);
  await page.waitForFunction(() => !document.querySelector('.editor-bar-commands [title^="Checking"], .editor-bar-history [title^="Checking"]')
    && document.querySelectorAll(".editor-bar-history .action-btn, .editor-bar-commands .action-btn").length === 3, null, { timeout: 10000 });
  const group = await page.evaluate(() => {
    const bar = document.querySelector(".editor-bar");
    const commands = [...bar.querySelectorAll(".editor-bar-history .action-btn, .editor-bar-commands .action-btn")]
      .sort((a, b) => a.getBoundingClientRect().left - b.getBoundingClientRect().left);
    const download = commands.at(-1);
    const back = bar.querySelector(".editor-bar-back");
    const divider = bar.querySelector(".editor-bar-divider").getBoundingClientRect();
    return {
      titles: commands.map(el => el.getAttribute("title") ?? ""),
      iconOnly: commands.every(el => el.classList.contains("action-btn--icon")),
      downloadText: download.textContent.trim(),
      downloadLabel: download.getAttribute("aria-label") ?? "",
      downloadPrimary: download.classList.contains("action-btn--primary"),
      primaries: [...bar.querySelectorAll(".action-btn--primary")].map(el => el.textContent.trim()),
      gapToBack: back.getBoundingClientRect().left - download.getBoundingClientRect().right,
      gapInside: Math.max(...commands.slice(1).map((el, i) => el.getBoundingClientRect().left - commands[i].getBoundingClientRect().right)),
      dividerBetween: divider.left > download.getBoundingClientRect().right && divider.right < back.getBoundingClientRect().left,
      dividerHeight: divider.height,
      order: [...bar.querySelectorAll(".editor-bar-history, .editor-bar-commands, .editor-bar-divider, .editor-bar-back, .editor-bar-next")]
        .sort((a, b) => a.getBoundingClientRect().left - b.getBoundingClientRect().left).map(el => el.className.split(" ").find(c => c.startsWith("editor-bar-"))),
    };
  });
  checks.add("the group is Undo, Redo, Download — icons only", group.iconOnly && group.titles.length === 3
    && group.titles[0] === "Undo" && group.titles[1] === "Redo" && group.titles[2].startsWith("Download map"), group.titles.join(" | "));
  checks.add("Download has no text and says what it does", group.downloadText === ""
    && group.downloadLabel === "Download map", group.downloadLabel);
  checks.add("Download is not the primary action; Next is, naming where it goes",
    !group.downloadPrimary && group.primaries.length === 1 && /^Next: \w/.test(group.primaries[0]), group.primaries.join());
  checks.add("the buttons of the group sit together", group.gapInside < 8, `${group.gapInside}px`);
  checks.add("a divider with room either side separates the group from Back", group.dividerBetween && group.gapToBack >= 24
    && group.dividerHeight >= 20, `${group.gapToBack}px, divider ${group.dividerHeight}px tall`);
  checks.add("the bar runs undo and redo, the commands, the divider, Back and Next",
    group.order.join() === "editor-bar-history,editor-bar-commands,editor-bar-divider,editor-bar-back,editor-bar-next", group.order.join());

  checks.section("the rail names the phase in every phase, and History stands apart from the move");
  for (const [path, phase, moves] of [[`/maps/${seed.sketchSlug}/sketch?phase=identity`, "Identity", true],
                                      [`/maps/${seed.sketchSlug}/sketch`, "History", false],
                                      [`/maps/${seed.mapSlug}/configure`, "Identity", true]]) {
    await open(path);
    if (phase === "History") await page.click('.nav-rail-foot .nav-btn:has(.nav-btn-caption:text-is("History"))');
    await page.waitForFunction((want) => document.querySelector(".nav-rail .nav-btn.active .nav-btn-caption")?.textContent.trim() === want,
      phase, { timeout: 10000 }).catch(() => {});
    const bar = await page.evaluate(() => ({
      phase: document.querySelector(".nav-rail .nav-btn.active .nav-btn-caption")?.textContent.trim(),
      crumb: !!document.querySelector(".editor-crumb a"),
      move: [...document.querySelectorAll(".editor-bar-back, .editor-bar-next")].map(el => el.textContent.trim()).join(),
    }));
    checks.add(`${path.split("?")[0].split("/").pop()} ${phase}: the crumb, the lit phase and ${moves ? "Back/Next" : "no move"}`,
      bar.crumb && bar.phase === phase && (moves ? bar.move.startsWith("Back,") : bar.move === ""), JSON.stringify(bar));
  }

  checks.section("the open phase lists its steps, and the rail folds to its glyphs");
  await open(`/maps/${seed.sketchSlug}/sketch?phase=identity`);
  const listed = await page.locator(".nav-rail .nav-step").allTextContents();
  checks.add("Identity lists Details and Symmetry", listed.map(text => text.trim()).join() === "Details,Symmetry", listed.join());
  checks.add("no other phase lists its steps", await page.locator(".nav-rail .nav-steps").count() === 1);
  // The phase opens on its first step by rewriting the URL once its layout loads; a click before that rewrite
  // is overwritten by it, so the pick waits for the step the phase opened on.
  await page.waitForURL(/step=details/, { timeout: 10000 }).catch(() => {});
  await page.click(".nav-rail .nav-step >> text=Symmetry");
  await page.waitForURL(/step=symmetry/, { timeout: 10000 }).catch(() => {});
  checks.add("a step picked in the rail opens it", /step=symmetry/.test(page.url()), page.url());
  const openWidth = (await page.locator(".app-body > .nav-rail").boundingBox()).width;
  await page.click(".nav-rail-fold");
  await page.waitForTimeout(300);
  const folded = await page.evaluate(() => {
    const rail = document.querySelector(".app-body > .nav-rail");
    const caption = rail.querySelector(".nav-btn-caption").getBoundingClientRect();
    return { width: rail.getBoundingClientRect().width, caption: caption.width * caption.height,
             title: rail.querySelector(".nav-btn.active").getAttribute("title"),
             dots: rail.querySelectorAll(".nav-step").length,
             stepTitle: rail.querySelector('.nav-step[aria-current]')?.getAttribute("title") };
  });
  checks.add("folded, the rail is the glyphs alone", folded.width < openWidth / 2 && folded.caption <= 1, JSON.stringify(folded));
  checks.add("and names each on hover", folded.title === "Identity" && folded.stepTitle === "Symmetry", JSON.stringify(folded));
  checks.add("the open phase keeps a dot for each step", folded.dots === 2, `${folded.dots}`);
  await open(`/maps/${seed.sketchSlug}/sketch?phase=identity`);
  checks.add("the fold is remembered", (await page.locator(".app-body > .nav-rail--folded").count()) === 1);
  await page.click(".nav-rail-fold");
  await page.waitForTimeout(300);
  checks.add("and undone", (await page.locator(".app-body > .nav-rail--folded").count()) === 0);

  /** Where the bar, its foot and the rail sit, and what the foot holds. */
  const layout = () => page.evaluate(() => {
    const box = (selector) => {
      const el = document.querySelector(selector);
      if (!el || getComputedStyle(el).display === "none") return null;
      const rect = el.getBoundingClientRect();
      return { top: Math.round(rect.top), bottom: Math.round(rect.bottom), height: Math.round(rect.height), width: Math.round(rect.width) };
    };
    return {
      window: window.innerHeight,
      bar: box(".editor-bar"), foot: box(".editor-bar-foot"), rail: box(".app-body > .nav-rail"),
      picker: box(".editor-bar-picker"), next: box(".editor-bar-next"),
      history: !!document.querySelector(".editor-bar-foot .editor-bar-history .action-btn"),
    };
  });

  checks.section("on a tablet the move is a foot pinned to the window's bottom, beside a rail column");
  await page.setViewportSize({ width: 768, height: 1024 });
  await open(`/maps/${seed.sketchSlug}/sketch?phase=draw`);
  let at = await layout();
  checks.add("the foot rests on the window's bottom", at.foot?.bottom === at.window, JSON.stringify(at.foot));
  checks.add("it holds Undo and Redo, with Next", at.history && !at.picker && !!at.next, JSON.stringify(at));
  checks.add("the rail is a column beside the page", !!at.rail && at.rail.top >= at.bar.bottom - 1, JSON.stringify(at.rail));
  await page.mouse.wheel(0, 600);
  await page.waitForTimeout(400);
  at = await layout();
  checks.add("scrolled, the bar is still at the top and the foot at the bottom", at.bar.top === 0 && at.foot.bottom === at.window,
    `bar ${at.bar.top}, foot ${at.foot.bottom} of ${at.window}`);

  checks.section("on a phone the foot's middle opens a sheet drawing the rail");
  page = await newPage(browser, { width: 390, height: 844, touch: true });
  await open(`/maps/${seed.sketchSlug}/sketch?phase=draw`);
  const mark = await page.locator(".editor-studio-btn").boundingBox();
  checks.add("the studio's mark is a finger's size", mark.width >= 44 && mark.height >= 44, `${mark.width} × ${mark.height}`);
  at = await layout();
  checks.add("no rail is drawn", at.rail === null, JSON.stringify(at.rail));
  checks.add("the foot's middle is the phase and step", !!at.picker, JSON.stringify(at));
  checks.add("the bar and the foot together take under a sixth of the window",
    at.bar.height + at.foot.height < at.window / 6, `${at.bar.height} + ${at.foot.height} of ${at.window}`);
  const picked = (await page.locator(".editor-bar-picker").textContent())?.replace(/\s+/g, " ").trim();
  checks.add("it names the phase and the step", /^Draw \w+/.test(picked ?? ""), picked);
  await page.click(".editor-bar-picker");
  await page.waitForSelector(".editor-sheet", { timeout: 5000 });
  const sheet = await page.evaluate(() => {
    const rows = [...document.querySelectorAll(".editor-sheet .nav-btn, .editor-sheet .nav-step")]
      .sort((a, b) => a.getBoundingClientRect().top - b.getBoundingClientRect().top);
    return {
      rows: rows.map(el => (el.classList.contains("nav-step") ? "  " : "") + el.textContent.trim()),
      focus: document.activeElement?.classList.contains("editor-sheet"),
      short: Math.min(...rows.map(el => el.getBoundingClientRect().height)),
    };
  });
  const drawAt = sheet.rows.indexOf("Draw");
  checks.add("it lists every phase", sheet.rows.filter(row => !row.startsWith(" ")).length === 7, sheet.rows.join(" | "));
  checks.add("with the open phase's steps under it", drawAt >= 0 && sheet.rows[drawAt + 1]?.startsWith("  ")
    && sheet.rows.slice(drawAt + 1).findIndex(row => !row.startsWith(" ")) >= 2, sheet.rows.join(" | "));
  checks.add("it takes focus, and every row is a finger's height", sheet.focus && sheet.short >= 40, `${sheet.short}px`);
  await page.keyboard.press("Escape");
  await page.waitForTimeout(300);
  checks.add("Escape closes it", await page.locator(".editor-sheet").count() === 0);
  await page.click(".editor-bar-picker");
  await page.locator('.editor-sheet .nav-btn:has(.nav-btn-caption:text-is("Terraform"))').click();
  await page.waitForTimeout(500);
  checks.add("a phase picked in it opens that phase and closes it",
    await page.locator(".editor-sheet").count() === 0
    && /Terraform/.test((await page.locator(".editor-bar-picker").textContent()) ?? ""));

  checks.section("at phone width the bar fits");
  for (const [tool, path] of TOOLS) {
    await open(path);
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    checks.add(`${tool} fits the width`, overflow <= 0, `${overflow}px over`);
  }
} catch (e) {
  page.faults.push(`editor bar: ${String(e).split("\n").map(line => line.trim()).filter(Boolean).slice(0, 12).join(" ; ")}`);
}
const faults = page === wide ? wide.faults : [...wide.faults, ...page.faults];
checks.add("and the checks raised nothing", faults.length === 0, faults.slice(0, 3).join(" | "));

await browser.close();
checks.finish();
