/** Pure measures of points and of the lines of `[[x,z], …]` between them. No DOM. */

/** How far one point lies from another. */
export function distance(ax, az, bx, bz) {
  return Math.hypot(bx - ax, bz - az);
}

/** The length of the line `points` from its first point to its last. */
export function lineLength(points) {
  let length = 0;
  for (let i = 1; i < points.length; i++) length += distance(...points[i - 1], ...points[i]);
  return length;
}

/** The line's point nearest (x, z), and the `edge` it lies on, counted from 1; null under two points. */
export function nearestOnLine(points, x, z) {
  let best = null;
  for (let i = 1; i < points.length; i++) {
    const [ax, az] = points[i - 1], [bx, bz] = points[i];
    const dx = bx - ax, dz = bz - az;
    const lengthSq = dx * dx + dz * dz;
    const t = lengthSq === 0 ? 0 : Math.max(0, Math.min(1, ((x - ax) * dx + (z - az) * dz) / lengthSq));
    const nearX = ax + t * dx, nearZ = az + t * dz;
    const away = distance(nearX, nearZ, x, z);
    if (!best || away < best.distance) best = { x: nearX, z: nearZ, distance: away, edge: i };
  }
  return best;
}

/** How far a point lies from a segment, its two ends included. */
export function distToSegment(x, z, ax, az, bx, bz) {
  return nearestOnLine([[ax, az], [bx, bz]], x, z).distance;
}

/** The step of length one from `from` toward `to`; `[0, 0]` where they are one point. */
export function stepToward([ax, az], [bx, bz]) {
  const length = distance(ax, az, bx, bz) || 1;
  return [(bx - ax) / length, (bz - az) / length];
}
