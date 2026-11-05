// Rysuje ikony public/icon/{16,32,48,128}.png: tarcza z punktem (wzór w assets/icon.svg).
import { mkdirSync, writeFileSync } from 'node:fs';
import { deflateSync } from 'node:zlib';

const crcTable = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});

function crc32(buffer) {
  let c = 0xffffffff;
  for (const byte of buffer) c = crcTable[(c ^ byte) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function chunk(type, data) {
  const length = Buffer.alloc(4);
  length.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(body));
  return Buffer.concat([length, body, crc]);
}

/** Tarcza w układzie 0..1: góra prostokątna, dół zwężający się do szpica. */
function insideShield(x, y) {
  if (y < 0.08 || y > 0.94) return false;
  const halfWidth = y < 0.55 ? 0.4 : 0.4 * Math.sqrt(Math.max(0, 1 - ((y - 0.55) / 0.39) ** 2));
  return Math.abs(x - 0.5) <= halfWidth;
}

function insideDot(x, y) {
  return (x - 0.5) ** 2 + (y - 0.46) ** 2 <= 0.16 ** 2;
}

function renderPng(size) {
  const samples = 4;
  const row = size * 4 + 1;
  const pixels = Buffer.alloc(row * size);

  for (let py = 0; py < size; py++) {
    pixels[py * row] = 0;
    for (let px = 0; px < size; px++) {
      let shield = 0;
      let dot = 0;
      for (let sy = 0; sy < samples; sy++) {
        for (let sx = 0; sx < samples; sx++) {
          const x = (px + (sx + 0.5) / samples) / size;
          const y = (py + (sy + 0.5) / samples) / size;
          if (insideShield(x, y)) shield++;
          if (insideDot(x, y)) dot++;
        }
      }

      const total = samples * samples;
      const dotShare = dot / Math.max(shield, 1);
      const offset = py * row + 1 + px * 4;
      pixels[offset] = Math.round(99 + (255 - 99) * dotShare);
      pixels[offset + 1] = Math.round(102 + (255 - 102) * dotShare);
      pixels[offset + 2] = Math.round(241 + (255 - 241) * dotShare);
      pixels[offset + 3] = Math.round((255 * shield) / total);
    }
  }

  const header = Buffer.alloc(13);
  header.writeUInt32BE(size, 0);
  header.writeUInt32BE(size, 4);
  header[8] = 8;
  header[9] = 6;

  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(pixels)),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

const directory = new URL('../public/icon/', import.meta.url);
mkdirSync(directory, { recursive: true });
for (const size of [16, 32, 48, 128]) {
  writeFileSync(new URL(`${size}.png`, directory), renderPng(size));
}
