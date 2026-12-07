// Recreates the original, procedurally drawn brush library and application icon.
// Run with Node.js. The generated assets are already included for normal builds.
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');
const out = path.join(__dirname, '..', 'assets');
fs.mkdirSync(out, { recursive: true });
const clamp = x => Math.max(0, Math.min(1, x));
const smooth = x => { x = clamp(x); return x * x * (3 - 2 * x); };
const mix = (a, b, t) => a + (b - a) * t;
function hash(x, y, seed = 0) {
  let t = Math.imul(x, 374761393) + Math.imul(y, 668265263) + Math.imul(seed + 11, 144269);
  t = Math.imul(t ^ (t >>> 13), 1274126177);
  return ((t ^ (t >>> 16)) >>> 0) / 4294967296;
}
function noise(x, y, seed = 0) {
  const i = Math.floor(x), j = Math.floor(y);
  const u = smooth(x - i), v = smooth(y - j);
  return mix(mix(hash(i, j, seed), hash(i + 1, j, seed), u),
             mix(hash(i, j + 1, seed), hash(i + 1, j + 1, seed), u), v);
}
function dry(x, y, flat) {
  const curve = flat ? -0.24 * x : -0.49 * x + 0.21 * x * x - 0.10;
  const v = (y - curve) / (flat ? 0.58 : 0.20 + 0.33 * (1 - x * x) + 0.12 * x);
  const strand = v + 0.025 * Math.sin(4 * x + 7 * v) + 0.012 * Math.sin(8 * x + v);
  const a = noise(0, strand * 33, 1), b = noise(x * 2.8, strand * 92, 3);
  const left = flat ? -0.79 + 0.075 * v : -0.94 + 0.18 * Math.abs(v);
  const right = flat ? 0.85 - 0.1 * v : 0.96 - 0.23 * v * v;
  const edges = smooth((x - left - 0.32 * a * a) * 55) * smooth((right - x - 0.31 * (1 - a) * (1 - a)) * 55);
  const thick = clamp((1 - Math.abs(v)) * 5 + 0.9 * a - 0.45);
  const gaps = smooth((0.72 * a + 0.44 * b + (flat ? 0.30 : 0.05) - 0.25 - 0.22 * Math.abs(v) - 0.15 * x) * 6);
  return edges * thick * gaps * (0.67 + 0.33 * b);
}
const drops = Array.from({length: 80}, (_, i) => {
  const theta = hash(i, 0) * Math.PI * 2, r = Math.pow(hash(i, 1), 0.65);
  return [r * 0.85 * Math.cos(theta), r * 0.88 * Math.sin(theta),
    0.006 + 0.12 * Math.pow(hash(i, 2), 3) * (1.3 - r), 0.68 + 0.32 * hash(i, 3)];
});
function splatter(x, y) {
  let a = 0;
  for (const [cx, cy, r, ink] of drops) {
    if (Math.abs(x - cx) > r || Math.abs(y - cy) > 1.2 * r) continue;
    a = Math.max(a, ink * smooth((r - Math.hypot(x - cx, (y - cy) * 0.9)) * 170));
  }
  const edge = 0.21 + 0.10 * Math.sin(5 * Math.atan2(y + 0.09, x + 0.16)) + 0.11 * noise(9 * x, 9 * y);
  return Math.max(a, smooth((edge - Math.hypot(x + 0.16, y + 0.09)) * 80) * 0.96);
}
function graphite(x, y, i, j) {
  const v = y + 0.70 * x - 0.038 * Math.sin(6 * x + y * 4);
  const line = Math.round(v / 0.125);
  const delta = Math.abs(v - line * 0.125 - 0.015 * Math.sin(13 * x + line));
  const end = Math.abs(x + 0.35 * v + (hash(line, 2) - 0.5) * 0.26);
  return smooth((0.038 + 0.025 * noise(x * 20, v * 20) - delta) * 40) *
    smooth((0.72 - end - 0.18 * v * v) * 20) * smooth((0.55 - Math.abs(v)) * 20) *
    (0.30 + 0.7 * hash(i, j));
}
function chalk(x, y, i, j) {
  const v = y + 0.24 * x + 0.11 * Math.sin(3 * x);
  const r = Math.hypot(x / 0.92, v / 0.62);
  const grain = 0.45 * noise(x * 24, y * 35) + 0.55 * hash(i, j);
  return smooth((1.12 - r - 0.25 * noise(9 * x, 8 * y)) * 4) * smooth((grain - 0.25 - 0.21 * r) * 4);
}
function wash(x, y) {
  const a = Math.atan2(y, x), r = Math.hypot(x, y);
  const edge = 0.78 + 0.07 * Math.sin(a * 3) + 0.035 * Math.sin(a * 7 + 1) + 0.025 * noise(19 * x, 19 * y);
  const d = edge - r;
  const interior = 0.20 + 0.31 * noise(x * 3, y * 3) + 0.14 * noise(x * 13, y * 13);
  return smooth(d * 66) * (interior + 0.42 * Math.exp(-d * d * 1100) + 0.12 * smooth((0.40 - Math.hypot(x + 0.35, y - 0.17)) * 13));
}
function charcoal(x, y, i, j) {
  const u = 0.94 * x - 0.28 * y, v = 0.28 * x + 0.94 * y;
  const edge = Math.max(Math.abs(u) / 0.74, Math.abs(v) / 0.53);
  return smooth((1.13 - edge - noise(x * 12, y * 15) * 0.20) * 17) *
    smooth((0.32 * noise(u * 15, v * 36) + 0.36 * noise(u * 3, v * 94) + 0.45 * hash(i, j) - 0.23) * 4);
}
function rake(x, y) {
  const v = y + 0.32 * Math.sin(2.5 * x) - 0.17 * x;
  const line = Math.round(v / 0.14);
  return Math.abs(line) > 3 ? 0 : smooth((0.031 - Math.abs(v - line * 0.14)) * 95) *
    smooth((0.86 - Math.abs(x + 0.08 * Math.sin(line))) * 17) * (0.72 + 0.28 * noise(x * 23, line));
}
const tips = [
  ['Trockenpinsel', 640, 288, (x, y) => dry(x, y, false)],
  ['Graphitschraffur', 420, 356, graphite],
  ['Tuschespritzer', 420, 400, splatter],
  ['Flachborste', 512, 288, (x, y) => dry(x, y, true)],
  ['Kreidekorn', 448, 320, chalk],
  ['Aquarelllasur', 384, 352, wash],
  ['Weiche Rundspitze', 320, 320, (x, y) => smooth((0.9 - Math.hypot(x,y)) / 0.75)],
  ['Zeichenkohle', 432, 304, charcoal],
  ['Borstenfächer', 528, 272, rake],
];
function u16(n) { const b = Buffer.alloc(2); b.writeUInt16BE(n); return b; }
function u32(n) { const b = Buffer.alloc(4); b.writeUInt32BE(n); return b; }
const sections = tips.map(([name, w, h, draw]) => {
  const pixels = Buffer.alloc(w * h);
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++)
    pixels[j * w + i] = Math.round(255 * clamp(draw(2 * (i + 0.5) / w - 1, 2 * (j + 0.5) / h - 1, i, j)));
  const title = Buffer.from(name + '\0', 'utf16le').swap16();
  const record = Buffer.concat([u32(0), u16(25), u32(title.length / 2), title, Buffer.from([1]),
    u16(0), u16(0), u16(h), u16(w), u32(0), u32(0), u32(h), u32(w), u16(8), Buffer.from([0]), pixels]);
  return Buffer.concat([u16(2), u32(record.length), record]);
});
fs.writeFileSync(path.join(out, 'Beispielsammlung.abr'), Buffer.concat([u16(2), u16(tips.length), ...sections]));

// Draw a scalable three-bristle mark into PNG-backed Windows icon entries.
function crc32(buf) {
  let c = -1;
  for (const byte of buf) { c ^= byte; for (let i = 0; i < 8; i++) c = (c >>> 1) ^ ((c & 1) ? 0xEDB88320 : 0); }
  return (c ^ -1) >>> 0;
}
function chunk(name, data) {
  const body = Buffer.concat([Buffer.from(name), data]);
  return Buffer.concat([u32(data.length), body, u32(crc32(body))]);
}
function iconPng(s) {
  const rows = Buffer.alloc(s * (1 + s * 4));
  for (let y = 0; y < s; y++) for (let x = 0; x < s; x++) {
    let paint = 0, visible = 0;
    for (let sy = 0; sy < 4; sy++) for (let sx = 0; sx < 4; sx++) {
      const u = (x + (sx + 0.5) / 4) / s, v = (y + (sy + 0.5) / 4) / s;
      if (Math.hypot(Math.max(0, Math.abs(u - 0.5) - 0.31), Math.max(0, Math.abs(v - 0.5) - 0.31)) > 0.18) continue;
      visible++;
      const q = u + 0.57 * v;
      if ((q > 0.46 && q < 0.57 && v > 0.39 && v < 0.76) ||
          (q > 0.64 && q < 0.78 && v > 0.24 && v < 0.75) ||
          (q > 0.85 && q < 0.98 && v > 0.23 && v < 0.58)) paint++;
    }
    const o = y * (1 + 4 * s) + 1 + x * 4;
    [208, 235, 149].forEach((value,k) => { rows[o + k] = mix(value, [34,42,30][k], visible ? paint / visible : 0); });
    rows[o + 3] = 255 * visible / 16;
  }
  const head = Buffer.alloc(13); head.writeUInt32BE(s); head.writeUInt32BE(s,4); head[8] = 8; head[9] = 6;
  return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]), chunk('IHDR', head), chunk('IDAT', zlib.deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]);
}
const sizes = [16, 24, 32, 48, 64, 256], icons = sizes.map(iconPng);
const header = Buffer.alloc(6 + sizes.length * 16); header.writeUInt16LE(1, 2); header.writeUInt16LE(sizes.length, 4);
let offset = header.length;
icons.forEach((png, i) => {
  const n = 6 + i * 16, s = sizes[i];
  header[n] = header[n + 1] = s % 256; header.writeUInt16LE(1, n + 4); header.writeUInt16LE(32, n + 6);
  header.writeUInt32LE(png.length, n + 8); header.writeUInt32LE(offset, n + 12); offset += png.length;
});
fs.writeFileSync(path.join(out, 'BrushViewer.ico'), Buffer.concat([header, ...icons]));
