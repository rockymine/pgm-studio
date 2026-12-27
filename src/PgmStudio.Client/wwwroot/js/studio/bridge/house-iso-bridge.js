/** Attach a 3-D surface to `wrapEl`, or null where WebGL cannot run. */
export async function mount(wrapEl) {
  let scene, meshColumns;
  try {
    const [iso, columns] = await Promise.all([
      import("/js/studio/render/iso-webgl.js"),
      import("/js/studio/render/column-mesh.js"),
    ]);
    meshColumns = columns.meshColumns;
    scene = new iso.IsoScene(wrapEl);
  } catch (e) {
    console.warn("[house-iso] 3-D preview unavailable:", e?.message ?? e);
    return null;
  }

  let payload = null, mesh = null, yaw = 30;

  function paint() {
    if (!mesh) return;
    const { width, height } = wrapEl.getBoundingClientRect();
    scene.render(mesh, Math.max(1, width), Math.max(1, height), yaw, payload);
  }

  // The wrap is a panel the author can drag wider, and a WebGL canvas does not reflow the way a picture does.
  const observer = new ResizeObserver(paint);
  observer.observe(wrapEl);
  // The wheel zooms at the pointer, a drag pans and a double-click shows the whole house again.
  const stopNavigating = scene.navigate(wrapEl);

  return {
    /** Draw the `columns` node of a TurnablePreviewDto. */
    draw(json) {
      try {
        payload = typeof json === "string" ? JSON.parse(json) : json;
      } catch (e) {
        console.warn("[house-iso] the preview's columns could not be read:", e?.message ?? e);
        return;
      }
      mesh = meshColumns(payload);
      paint();
    },

    show() { scene.show(); },
    hide() { scene.hide(); },

    /** A quarter turn, so four presses come back to where they started. */
    rotate() { yaw = (yaw + 90) % 360; paint(); },

    dispose() { observer.disconnect(); stopNavigating(); scene.dispose(); },
  };
}
