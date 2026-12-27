// studio.js — small JS-interop helpers for the studio UI.
// Lucide icons come from `<i data-lucide="...">` placeholders; the factory re-runs after Blazor renders
// so new/updated icons appear.
window.studio = {
  // The width/height here are a pre-paint fallback, not the source of truth: the stylesheet sizes every
  // glyph through `svg.lucide { width: var(--icon-md) }`, and these attributes only stop an icon being
  // briefly lucide's own 24px before it lands. They must stay equal to --icon-md (tokens.css) — a
  // presentation attribute loses to any CSS rule, so a mismatch shows only as that first-paint jump.
  icons() {
    if (window.lucide && typeof window.lucide.createIcons === "function") {
      window.lucide.createIcons({ attrs: { "stroke-width": "1.5", width: "16", height: "16" } });
    }
  },

  // The size an element is drawn at, in CSS pixels — what a mark drawn on a scaled picture is divided by to
  // count it in the picture's own pixels.
  elementSize(el) {
    const box = el ? el.getBoundingClientRect() : null;
    return box ? { width: box.width, height: box.height } : { width: 0, height: 0 };
  },

  // Tell a component when its tab comes back into view or into focus — when a board may have moved behind it.
  // One watcher an owner, named as `registerKeys` names one; unwatching forgets it.
  watchTabShown(owner, component, method) {
    this.unwatchTabShown(owner);
    const shown = () => { if (document.visibilityState === "visible") component.invokeMethodAsync(method); };
    window.addEventListener("focus", shown);
    document.addEventListener("visibilitychange", shown);
    (this._tabWatchers ??= new Map()).set(owner, shown);
  },

  unwatchTabShown(owner) {
    const shown = this._tabWatchers?.get(owner);
    if (!shown) return;
    window.removeEventListener("focus", shown);
    document.removeEventListener("visibilitychange", shown);
    this._tabWatchers.delete(owner);
  },

  // Scroll a scrolling element to its end — a thread to its newest message.
  scrollToEnd(el) {
    if (el) el.scrollTop = el.scrollHeight;
  },

  // Keep a picture for a note: the image at `src` (already in the browser's cache, since it is on screen) is
  // drawn to a canvas, encoded as WebP at quality 85 — a PNG where the browser cannot encode WebP — and posted
  // to api/notes/pictures. Answers the hash the studio names it by, or null where any step failed.
  async keepPicture(src) {
    try {
      const image = new Image();
      image.src = src;
      await image.decode();
      const canvas = document.createElement("canvas");
      canvas.width = image.naturalWidth;
      canvas.height = image.naturalHeight;
      canvas.getContext("2d").drawImage(image, 0, 0);
      const blob = await new Promise(resolve => canvas.toBlob(resolve, "image/webp", 0.85));
      if (!blob) return null;
      const answer = await fetch("api/notes/pictures", {
        method: "POST", body: blob, headers: { "content-type": blob.type || "application/octet-stream" },
      });
      return answer.ok ? (await answer.json()).hash : null;
    } catch { return null; }
  },

  // Smooth-scroll an in-page section into view by id. Used by the /authoring concept page's left
  // nav: plain `<a href="#id">` anchors get intercepted by Blazor's router (they resolve to the app
  // root), so the nav calls this with preventDefault instead.
  // Bring a list's selected row into view: its group's head at the top where the row shows with it, the row
  // centred otherwise. A row already in view is left where it is.
  revealSelected(list) {
    if (!list) return;
    const row = list.querySelector('[aria-selected="true"]');
    if (!row) { list.scrollTop = 0; return; }
    const base = list.getBoundingClientRect().top - list.scrollTop;
    const top = row.getBoundingClientRect().top - base;
    const groupTop = row.parentElement.getBoundingClientRect().top - base;
    if (top >= list.scrollTop && top + row.offsetHeight <= list.scrollTop + list.clientHeight) return;
    list.scrollTop = top + row.offsetHeight - groupTop < list.clientHeight * 0.8
      ? groupTop
      : Math.max(0, top - list.clientHeight / 2 + row.offsetHeight / 2);
  },

  scrollToId(id) {
    const el = document.getElementById(id);
    if (el) el.scrollIntoView({ behavior: "smooth", block: "start" });
  },

  // Bring an anchor's target into view and give it focus, so a deep link lands on its entry for a keyboard and a
  // screen reader as well as for the eye. The target's own scroll-margin keeps it clear of a sticky bar.
  revealId(id) {
    const el = document.getElementById(id);
    if (!el) return;
    el.scrollIntoView({ behavior: "smooth", block: "start" });
    if (el.tabIndex >= 0 || el.hasAttribute("tabindex")) el.focus({ preventScroll: true });
  },

  // Download a string as a file (the Configure wizard's XML export). Creates a Blob + a temporary
  // anchor and clicks it, so the bytes shown in the preview are exactly what lands on disk.
  downloadText(filename, text, mime) {
    const blob = new Blob([text], { type: mime || "application/octet-stream" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },

  // Save an already-fetched response body (a .NET stream reference) as a file. The caller checks the HTTP
  // status first, so a 409/500 error body is never written to disk — only a real 2xx export (a ZIP for
  // sketch maps, or map.xml otherwise) reaches here.
  async downloadStream(filename, streamRef, mime) {
    const buffer = await streamRef.arrayBuffer();
    const blob = new Blob([buffer], { type: mime || "application/octet-stream" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },

  // Infinite scroll: invoke dotnetRef.LoadMore() ([JSInvokable]) whenever `sentinelEl` scrolls near view.
  // Returns the IntersectionObserver as a JS reference; call .disconnect() on it to stop. The C# side guards
  // against overlapping loads, so a burst of intersections is safe.
  onScrollEnd(sentinelEl, dotnetRef) {
    if (!sentinelEl) return null;
    const obs = new IntersectionObserver(
      entries => { if (entries.some(e => e.isIntersecting)) dotnetRef.invokeMethodAsync("LoadMore"); },
      { rootMargin: "300px" });
    obs.observe(sentinelEl);
    return obs;
  },

  // Mount the hybrid world canvas. Uses a native dynamic import (absolute URL) so it bypasses
  // Blazor's fingerprinting import map (which 404s for arbitrary wwwroot modules under the dev host).
  async mountCanvas(svgEl, wrapEl, coordsEl, zoomEl, dotnetRef, slug, category) {
    const mod = await import("/js/studio/bridge/world-bridge.js");
    return mod.mount(svgEl, wrapEl, coordsEl, zoomEl, dotnetRef, slug, category);
  },

  // Mount the build-height side-view canvas. dotnetRef.OnHeightChanged(y) fires on drag.
  async mountSideview(canvasEl, dotnetRef, slug, axis) {
    const mod = await import("/js/studio/bridge/sideview-bridge.js");
    return mod.mount(canvasEl, dotnetRef, slug, axis);
  },

  // Mount the inspector's localised side-view slice. dotnetRef.OnSliceY(y) fires when the Y line is dragged.
  async mountSliceView(canvasEl, dotnetRef, slug) {
    const mod = await import("/js/studio/bridge/sideview-bridge.js");
    return mod.mountSlice(canvasEl, dotnetRef, slug);
  },

  // Mount the new-map landing's "Found" preview (NS): reuses the editor ConfigureRenderer over the
  // cached scan artifacts (works for an xml-less world with no regions tree).
  async mountScan(svgEl, wrapEl, slug) {
    const mod = await import("/js/studio/bridge/scan-bridge.js");
    return mod.mount(svgEl, wrapEl, slug);
  },

  // Mount the Sketch tool's Layout canvas: draw 2-D shapes → live island computation + mirror
  // preview. dotnetRef receives OnShapeSelected(id) / OnDirty(); the handle drives tool/operation/mode.
  async mountSketch(svgEl, wrapEl, coordsEl, zoomEl, dimEl, dotnetRef, slug) {
    const mod = await import("/js/studio/bridge/sketch-bridge.js");
    return mod.mount(svgEl, wrapEl, coordsEl, zoomEl, dimEl, dotnetRef, slug);
  },

  // Mount the library editor's 3-D view of the building it has open. Answers null when WebGL cannot run, so
  // the editor can say why instead of showing an empty box. The handle draws a preview's `columns` node.
  async mountTurnableView(wrapEl) {
    const mod = await import("/js/studio/bridge/turnable-view-bridge.js");
    return mod.mount(wrapEl);
  },

  // Bring an element into the scrolling column it sits in. A flat library document draws every section at
  // once, so its outline reaches a section rather than choosing which one exists.
  scrollIntoView(id) {
    document.getElementById(id)?.scrollIntoView({ block: "nearest", behavior: "smooth" });
  },

  // ── the keyboard ──────────────────────────────────────────────────────────
  // One registry owns every binding in the app (shared/keys.js); this is how Blazor reaches it. A host
  // registers a named set whose entries each call back into .NET, and drops the set by name when it
  // unmounts, so a chord can never outlive the component that answers it.
  //
  // `label` and `group` are required by the registry itself, which is what keeps the `?` sheet and the
  // Ctrl/Cmd+K palette — both rendered from it — complete without anyone maintaining a list.
  async registerKeys(ownerId, dotnetRef, entriesJson) {
    const keys = await import("/js/studio/shared/keys.js");
    const spec = typeof entriesJson === "string" ? JSON.parse(entriesJson) : entriesJson;
    keys.register(ownerId, (spec ?? []).map(entry => ({
      id: entry.id, keys: entry.keys, label: entry.label, group: entry.group,
      inField: !!entry.inField, priority: entry.priority ?? 0,
      run: () => dotnetRef.invokeMethodAsync("OnShortcut", entry.id),
    })));
  },
  async unregisterKeys(ownerId) {
    const keys = await import("/js/studio/shared/keys.js");
    keys.unregister(ownerId);
  },
  async showKeys() {
    const overlay = await import("/js/studio/shared/keys-overlay.js");
    overlay.openSheet();
  },
  async showPalette() {
    const overlay = await import("/js/studio/shared/keys-overlay.js");
    overlay.openPalette();
  },
  // Give the palette the .NET searcher (StudioSearch) it asks for maps, glossary terms and rules.
  async setPaletteSearch(dotnetRef) {
    const overlay = await import("/js/studio/shared/keys-overlay.js");
    overlay.setSearch(dotnetRef ? (needle) => dotnetRef.invokeMethodAsync("Find", needle) : null);
  },
  // Hand focus to the first element a selector finds, for a control whose opener lives in another component.
  focusFirst(selector) {
    document.querySelector(selector)?.focus();
  },
};

// ── Panel resize ───────────────────────────────────────────────────────
// Install the delegated `.sidebar-handle` drag-to-resize once at load. A native dynamic import (absolute
// URL) bypasses Blazor's fingerprinting import map, matching the mount* helpers above; the module installs a
// single document-level listener that serves every editor's panels.
import("/js/studio/shared/panel-resize.js").catch((e) => console.warn("[studio] panel-resize unavailable:", e?.message ?? e));

// ── The keyboard ────────────────────────────────────────────────────────────
// The registry installs its one listener on import; the overlay registers the two chords that open the
// sheet and the palette, so both are listed by the sheet they open. Every other binding is a tool's, and
// arrives when that tool mounts.
import("/js/studio/shared/keys-overlay.js")
  .then((mod) => mod.registerOverlayKeys())
  .catch((e) => console.warn("[studio] keyboard unavailable:", e?.message ?? e));

// ── Theme (dark default / light) ────────────────────────────────────────────
// The initial value is set by the inline no-flash script in index.html before any CSS
// loads; the <ThemeToggle> topbar button calls toggle(). The active sun/moon icon and all
// colours are driven by `data-theme` on <html> via CSS, so no JS-side icon sync is needed.
// SVG canvases re-resolve their var(--*) fills live on attribute change; the 2D side-view
// viewport stays dark (--bg-canvas) in every theme, so no canvas redraw is required —
// we still emit `pgm:themechange` for any listener that wants it.
window.studioTheme = {
  KEY: "pgm-theme",
  get() { return document.documentElement.getAttribute("data-theme") || "dark"; },
  set(t) {
    document.documentElement.setAttribute("data-theme", t);
    try { localStorage.setItem(this.KEY, t); } catch (e) { /* private mode */ }
    window.dispatchEvent(new CustomEvent("pgm:themechange", { detail: { theme: t } }));
  },
  toggle() { this.set(this.get() === "light" ? "dark" : "light"); },
};

// ── Rail fold ───────────────────────────────────────────────────────────────
// Which editors' chapter lists are folded to their glyphs, by tool, in this browser. The NavRail reads it before
// its first render, so a folded rail is never drawn open first.
window.studioRailFold = {
  KEY: "pgm-rail-folded",
  read() {
    try { return (localStorage.getItem(this.KEY) || "").split(" ").filter(Boolean); } catch (e) { return []; }
  },
  isFolded(tool) { return this.read().includes(tool); },
  set(tool, folded) {
    const tools = this.read().filter(t => t !== tool);
    if (folded) tools.push(tool);
    try { localStorage.setItem(this.KEY, tools.join(" ")); } catch (e) { /* private mode: this page only */ }
    window.dispatchEvent(new Event("resize"));
    return folded;
  },
};

// ── Text size ───────────────────────────────────────────────────────────────
// `data-text-size` on <html> picks the --ui-scale every size token multiplies (tokens.css). The inline
// script in index.html applies the stored value before any CSS loads. A canvas sizes itself on resize, so a
// change dispatches one to let every viewport re-measure.
window.studioTextSize = {
  KEY: "pgm-text-size",
  SIZES: ["small", "default", "large", "larger"],
  get() { return document.documentElement.getAttribute("data-text-size") || "default"; },
  set(size) {
    if (!this.SIZES.includes(size)) size = "default";
    document.documentElement.setAttribute("data-text-size", size);
    try { localStorage.setItem(this.KEY, size); } catch (e) { /* private mode */ }
    window.dispatchEvent(new Event("resize"));
  },
};
