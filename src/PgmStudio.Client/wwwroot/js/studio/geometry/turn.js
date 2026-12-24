/** Pure angles about a point, turning from +x toward +z. No DOM. */

/** Degrees as radians. */
export const radians = (degrees) => degrees * Math.PI / 180;

/** The angle of (x, z) about `pivot` `[px, pz]`, in radians. */
export const angleAbout = ([px, pz], x, z) => Math.atan2(z - pz, x - px);

/** The shorter way from one angle to another, in radians, negative against the turn. */
export function turnBetween(from, to) {
  let turn = to - from;
  while (turn > Math.PI) turn -= 2 * Math.PI;
  while (turn < -Math.PI) turn += 2 * Math.PI;
  return turn;
}

/** The ellipse about (cx, cz) as an open ring of `count` points, its x radius turned by `degrees`. */
export function ellipseRing(cx, cz, radiusX, radiusZ, degrees, count) {
  const turn = radians(degrees), cos = Math.cos(turn), sin = Math.sin(turn);
  const ring = [];
  for (let k = 0; k < count; k++) {
    const angle = k / count * Math.PI * 2, u = Math.cos(angle) * radiusX, v = Math.sin(angle) * radiusZ;
    ring.push([cx + u * cos - v * sin, cz + u * sin + v * cos]);
  }
  return ring;
}
