/** The browser twin of Geom's StrokeOutline and the pieces it stands on; its numbers match C#. */

export const SMOOTH_SAMPLES = 8;    // curve samples per drawn segment
const TAPER_ENDS   = 0.35;          // what is left of the width where a tapered stroke runs out
const CAP_STEPS    = 8;
const REACH_STEP   = 0.125;
const ROUGH_OCTAVES = 3;

/**
 * The drawn points as the dense curve the band is centred on — what a preview strokes, too.
 *
 * A two-point line is densified rather than passed through: it has no curve to sample, but a width that
 * varies along the stroke needs somewhere to vary, and left at two points a taper reads only its two ends
 * and comes out uniformly thin.
 */
export function strokeCenterline(vertices) {
  if (!vertices || vertices.length < 2) return [];
  if (vertices.length === 2) return subdivide(vertices[0], vertices[1]);
  return catmullRom(vertices, SMOOTH_SAMPLES);
}

// The same point count a spline of one segment gives, so a straight stroke and a curved one vary at the same
// rate along their length.
function subdivide(from, to) {
  const points = [];
  for (let i = 0; i <= SMOOTH_SAMPLES; i++) {
    const t = i / SMOOTH_SAMPLES;
    points.push([from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t]);
  }
  return points;
}

/** The closed ring round a stroke, empty for a route of one point. */
export function strokeRing(prop) {
  const wanders = prop.rough?.share > 0;
  const drawn = strokeCenterline(prop.points);
  const centerline = wanders && drawn.length > 1 ? everyBlock(drawn) : drawn;
  const radius = prop.radius ?? 2;
  if (centerline.length < 2 || radius <= 0) return [];
  const last = centerline.length - 1;
  const width = at => prop.ends === "tapered" ? radius * taperedShare(at / last) : radius;
  // How far from the line's middle the edge stands, on the way that leads to `edge`.
  const reach = (middle, edge, at) => {
    if (!wanders) return width(at);
    const [x, z] = way(middle, edge);
    let found = 0;
    for (let next = REACH_STEP; next <= width(at) / (1 + roughness(prop.rough, middle[0] + x * next, middle[1] + z * next)); next += REACH_STEP) found = next;
    return found;
  };
  const moved = at => edge => {
    const [x, z] = way(centerline[at], edge), far = reach(centerline[at], edge, at);
    return [centerline[at][0] + x * far, centerline[at][1] + z * far];
  };
  const even = ribbon(centerline, () => [radius, radius]), count = centerline.length;
  const ring = ribbon(centerline, at => [reach(centerline[at], even[at], at), reach(centerline[at], even[2 * count - 1 - at], at)]);
  if (ring.length < 3) return [];
  if (prop.ends === "round" && ring.length === 2 * centerline.length) {
    const n = centerline.length;
    const endCap = cap(centerline[n - 1], ring[n - 1], ring[n]);
    const startCap = cap(centerline[0], ring[ring.length - 1], ring[0]);
    ring.splice(n, 0, ...(wanders ? endCap.map(moved(n - 1)) : endCap));
    ring.push(...(wanders ? startCap.map(moved(0)) : startCap));
  }
  ring.push(ring[0]);
  return ring;
}

function way(from, to) {
  const x = to[0] - from[0], z = to[1] - from[1], length = Math.hypot(x, z);
  return length > 0 ? [x / length, z / length] : [0, 0];
}

function everyBlock(line) {
  const points = [line[0]];
  for (let at = 1; at < line.length; at++) {
    const from = line[at - 1], to = line[at];
    const steps = Math.max(1, Math.ceil(Math.hypot(to[0] - from[0], to[1] - from[1])));
    for (let step = 1; step <= steps; step++)
      points.push([from[0] + (to[0] - from[0]) * step / steps, from[1] + (to[1] - from[1]) * step / steps]);
  }
  return points;
}

/** How far a rough edge moves at a place, a share of its distance from the middle; the twin of Fields' Roughness. */
export function roughness({ cell, share, seed = 0 }, x, z) {
  let sum = 0, amplitude = 1, total = 0, width = cell > 0 ? cell : 1;
  for (let octave = 0; octave < ROUGH_OCTAVES; octave++) {
    sum += amplitude * valueNoise(x / width, z / width, (seed + octave * 101) | 0);
    total += amplitude;
    amplitude *= 0.5;
    width = Math.max(1, width / 2);
  }
  return share * (sum / total * 2 - 1);
}

function valueNoise(x, z, seed) {
  const ix = Math.floor(x), iz = Math.floor(z), fx = fade(x - ix), fz = fade(z - iz);
  const near = hash(ix, iz, seed) + (hash(ix + 1, iz, seed) - hash(ix, iz, seed)) * fx;
  const far = hash(ix, iz + 1, seed) + (hash(ix + 1, iz + 1, seed) - hash(ix, iz + 1, seed)) * fx;
  return near + (far - near) * fz;
}

function fade(t) { return t * t * t * (t * (t * 6 - 15) + 10); }

function hash(ix, iz, seed) {
  let mixed = (Math.imul(ix, 374761393) + Math.imul(iz, 668265263) + Math.imul(seed, 2147483647)) | 0;
  mixed = Math.imul(mixed ^ (mixed >>> 13), 1274126177);
  return ((mixed ^ (mixed >>> 16)) >>> 0) / 4294967296;
}

function cap(centre, from, to) {
  const [fx, fz] = [from[0] - centre[0], from[1] - centre[1]];
  const [tx, tz] = [to[0] - centre[0], to[1] - centre[1]];
  const start = Math.atan2(fz, fx), fromRadius = Math.hypot(fx, fz), toRadius = Math.hypot(tx, tz);
  const points = [];
  for (let step = 1; step < CAP_STEPS; step++) {
    const share = step / CAP_STEPS;
    const angle = start - Math.PI * share;
    const reach = fromRadius + (toRadius - fromRadius) * share;
    points.push([centre[0] + reach * Math.cos(angle), centre[1] + reach * Math.sin(angle)]);
  }
  return points;
}

// The share of its half-width a tapered line has: whole at its middle, least at both ends.
function taperedShare(along) {
  return TAPER_ENDS + (1 - TAPER_ENDS) * Math.sin(Math.PI * along);
}

function catmullRom(points, samplesPerEdge) {
  if (points.length < 3) return points.map(([x, z]) => [x, z]);
  const p = [points[0], ...points, points[points.length - 1]];
  const out = [];
  for (let i = 1; i < p.length - 2; i++) {
    const p0 = p[i - 1], p1 = p[i], p2 = p[i + 1], p3 = p[i + 2];
    const t0 = 0, t1 = t0 + knot(p0, p1), t2 = t1 + knot(p1, p2), t3 = t2 + knot(p2, p3);
    for (let s = 0; s < samplesPerEdge; s++) {
      const t  = t1 + (t2 - t1) * s / samplesPerEdge;
      const a1 = mix(p0, p1, (t1 - t) / (t1 - t0), (t - t0) / (t1 - t0));
      const a2 = mix(p1, p2, (t2 - t) / (t2 - t1), (t - t1) / (t2 - t1));
      const a3 = mix(p2, p3, (t3 - t) / (t3 - t2), (t - t2) / (t3 - t2));
      const b1 = mix(a1, a2, (t2 - t) / (t2 - t0), (t - t0) / (t2 - t0));
      const b2 = mix(a2, a3, (t3 - t) / (t3 - t1), (t - t1) / (t3 - t1));
      out.push(mix(b1, b2, (t2 - t) / (t2 - t1), (t - t1) / (t2 - t1)));
    }
  }
  out.push([points[points.length - 1][0], points[points.length - 1][1]]);
  return out;
}

// centripetal knot delta = |b−a|^½ (floored so coincident control points don't divide by zero)
function knot(a, b) {
  const d = Math.sqrt(Math.hypot(b[0] - a[0], b[1] - a[1]));
  return d < 1e-6 ? 1e-6 : d;
}
function mix(a, b, wa, wb) { return [a[0] * wa + b[0] * wb, a[1] * wa + b[1] * wb]; }

function ribbon(centerline, offsetsAt) {
  const left = [], right = [];
  for (let i = 0; i < centerline.length; i++) {
    const [nx, nz] = vertexNormal(centerline, i);
    const [px, pz] = centerline[i], [toLeft, toRight] = offsetsAt(i);
    left.push([px + nx * toLeft, pz + nz * toLeft]);
    right.push([px - nx * toRight, pz - nz * toRight]);
  }
  right.reverse();
  return left.concat(right);
}
// Averaged left-hand unit normal at centerline vertex i.
function vertexNormal(c, i) {
  const n = c.length;
  if (i === 0)     return normal(c[0], c[1]);
  if (i === n - 1) return normal(c[i - 1], c[i]);
  const [ax, az] = normal(c[i - 1], c[i]);
  const [bx, bz] = normal(c[i], c[i + 1]);
  const mx = ax + bx, mz = az + bz;
  const len = Math.hypot(mx, mz);
  return len < 1e-9 ? [ax, az] : [mx / len, mz / len];
}
function normal(a, b) {
  const tx = b[0] - a[0], tz = b[1] - a[1];
  const len = Math.hypot(tx, tz);
  return len < 1e-9 ? [0, 0] : [-tz / len, tx / len];
}
