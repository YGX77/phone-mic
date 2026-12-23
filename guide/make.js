// Draws the guide pictures. Run: node guide/make.js <folder of the npm package sharp>
const fs = require('fs'), path = require('path'), sharp = require(path.resolve(process.argv[2]));
const T = '#1B6FEA', I = '#062B66', S = '#56699A', P = '#CDE2FD', A = '#F2A33A';
const text = (x, y, s, size = 20, fill = I, extra = '') => `<text x="${x}" y="${y}" font-size="${size}" fill="${fill}" ${extra}>${s}</text>`;
const mid = 'text-anchor="middle"', bold = 'font-weight="600"';
const box = (x, y, w, h, fill, r = 10, extra = '') => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}" ${extra}/>`;
const mic = (x, y, k, c = '#fff') => `<g transform="translate(${x} ${y}) scale(${k})"><path fill="${c}" d="M12,14c1.66,0 3,-1.34 3,-3V5c0,-1.66 -1.34,-3 -3,-3S9,3.34 9,5v6c0,1.66 1.34,3 3,3zM17,11c0,2.76 -2.24,5 -5,5s-5,-2.24 -5,-5H5c0,3.53 2.61,6.43 6,6.92V21h2v-3.08c3.39,-0.49 6,-3.39 6,-6.92h-2z"/></g>`;
const badge = (x, y, r = 34) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${T}"/>${mic(x - r * 0.72, y - r * 0.7, r * 0.06)}`;
const phone = (x, y, inner) => `<g transform="translate(${x} ${y})">${box(0, 0, 220, 400, I, 30)}${box(9, 9, 202, 382, '#EFF5FE', 22)}${box(85, 17, 50, 9, I, 5)}${inner}</g>`;
const laptop = (x, y, inner) => `<g transform="translate(${x} ${y})">${box(0, 0, 440, 290, I, 16)}${box(12, 12, 416, 262, '#fff', 6)}<path d="M-34 290h508l-16 26q-4 6 -12 6h-452q-8 0 -12 -6z" fill="#8FAAD0"/>${box(170, 290, 100, 9, '#6C88B2', 4)}${inner}</g>`;
const button = (x, y, w, h, s, fill = T, size = 20) => box(x, y, w, h, fill, 8) + text(x + w / 2, y + h / 2 + size * 0.35, s, size, '#fff', `${mid} ${bold}`);
const ring = (x, y, w, h) => `<rect x="${x - 8}" y="${y - 8}" width="${w + 16}" height="${h + 16}" rx="14" fill="none" stroke="${A}" stroke-width="6"/>`;
const arrow = (x1, x2, y) => `<path d="M${x1} ${y}H${x2 - 6}" stroke="${A}" stroke-width="9" stroke-linecap="round"/><path d="M${x2 - 22} ${y - 20}L${x2} ${y}L${x2 - 22} ${y + 20}" fill="none" stroke="${A}" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"/>`;
const wifi = (x, y, k = 1) => `<g transform="translate(${x} ${y}) scale(${k})" fill="none" stroke="${T}" stroke-width="9" stroke-linecap="round"><path d="M-46 -34a66 66 0 0 1 92 0M-29 -15a42 42 0 0 1 58 0"/><circle cy="8" r="5" fill="${T}"/></g>`;
const title = (s) => text(110, 74, s, 20, I, `${mid} ${bold}`);
const tap = (y) => `<circle cx="110" cy="${y}" r="62" fill="#CFE4FD"/><circle cx="110" cy="${y}" r="48" fill="#fff" stroke="#3A90FE" stroke-width="6"/>${mic(80, y - 31, 2.5, '#195AB5')}`;
const code = (x, y, size) => text(x, y, 'K7QF9-M2XTP', size, I, `${mid} font-weight="700" font-family="Consolas,monospace"`);

const pictures = {
  // The laptop shows the setup window.
  setup: laptop(220, 70, box(80, 38, 280, 210, '#fff', 8, `stroke="${P}" stroke-width="3"`) + badge(220, 92, 32)
    + text(220, 154, 'Phone Mic Setup', 20, I, `${mid} ${bold}`) + button(120, 184, 200, 44, 'Install') + ring(120, 184, 200, 44)),
  // The app file goes from the laptop to the phone.
  install: laptop(60, 90, badge(220, 104, 42) + text(220, 186, 'PhoneMic.apk', 24, I, `${mid} ${bold}`)) + arrow(526, 608, 220)
    + phone(630, 40, badge(110, 130, 40) + text(110, 212, 'Phone Mic', 22, I, `${mid} ${bold}`) + button(35, 262, 150, 48, 'Install') + ring(35, 262, 150, 48)),
  network: laptop(60, 90, wifi(220, 150, 1.5) + text(220, 212, 'Home Wi-Fi', 22, I, `${mid} ${bold}`)) + text(580, 232, '=', 56, A, `${mid} font-weight="700"`)
    + phone(630, 40, wifi(110, 180, 1.2) + text(110, 240, 'Home Wi-Fi', 22, I, `${mid} ${bold}`)),
  start: phone(330, 40, title('Phone Mic') + tap(170) + `<circle cx="110" cy="170" r="72" fill="none" stroke="${A}" stroke-width="6"/>` + text(110, 274, 'Tap to Start', 20, T, `${mid} ${bold}`)
    + box(22, 300, 176, 66, P, 12) + text(110, 324, 'Pairing code', 15, S, mid) + code(110, 351, 22)),
  pair: phone(40, 40, title('Phone Mic') + tap(160) + text(110, 262, 'Pairing code', 16, S, mid) + code(110, 308, 23) + ring(28, 280, 164, 40)) + arrow(278, 358, 260)
    + laptop(400, 90, text(220, 60, 'Phone Mic', 22, I, `${mid} ${bold}`) + text(80, 96, 'Pairing code', 16, S)
      + box(80, 106, 280, 48, '#fff', 10, `stroke="${T}" stroke-width="2"`) + code(220, 139, 26) + button(80, 184, 280, 50, 'Connect', T, 22) + ring(80, 184, 280, 50)),
  choose: laptop(220, 70, text(50, 60, 'Voice settings', 22, I, bold) + text(50, 94, 'Microphone', 16, S)
    + box(50, 112, 340, 50, '#fff', 6, `stroke="${S}" stroke-width="2"`) + mic(60, 125, 1, T) + text(94, 144, 'CABLE Output', 22, I, bold)
    + `<path d="M356 132l10 11l10 -11" fill="none" stroke="${S}" stroke-width="4"/>` + ring(50, 112, 340, 50)
    + [...Array(17)].map((_, i) => box(50 + i * 20, 204, 13, 28, i < 11 ? T : P, 4)).join('')),
};

const root = path.join(__dirname, '..'), out = path.join(root, 'android/res/drawable-nodpi');
fs.mkdirSync(out, { recursive: true });
for (const [name, body] of Object.entries(pictures)) {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="880" height="480" font-family="Segoe UI,sans-serif">${box(0, 0, 880, 480, '#D3E6FD', 0)}${body}</svg>`;
  sharp(Buffer.from(svg)).png({ palette: true, colours: 128 }).toFile(path.join(out, `guide_${name}.png`)).catch((e) => { console.error(e); process.exitCode = 1; });
}

// App icon: a small blue microphone in the title bar, a blue tile at larger sizes.
const logo = (waves, body) => `<g fill="none" stroke-linecap="round"><path d="M-47.8 -14A57 57 0 0 1 47.8 -14" stroke="${waves}" stroke-width="9"/><path d="M-28 -8A35 35 0 0 1 28 -8" stroke="${waves}" stroke-width="8.5"/><rect x="-20" width="40" height="62" rx="20" fill="${body}"/><path d="M-34.5 44a34.5 34.5 0 0 0 69 0M0 79V90" stroke="${body}" stroke-width="8"/><path d="M-11 91H11" stroke="${body}" stroke-width="7"/></g>`;
(async () => {
  const sizes = [16, 20, 24, 32, 40, 48, 64, 256], images = [];
  for (const s of sizes) {
    const small = s <= 24;
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${s}" height="${s}" viewBox="0 0 256 256">` + (small
      ? `<g transform="translate(128 78) scale(1.75)">${logo('#48A3FE', '#195AB5')}</g>`
      : `<defs><linearGradient id="a" x2="0" y2="1"><stop stop-color="#48A3FE"/><stop offset="1" stop-color="#1B6FEA"/></linearGradient></defs><rect x="8" y="8" width="240" height="240" rx="56" fill="url(#a)"/><g transform="translate(128 96) scale(1.2)">${logo('#CDE2FD', '#fff')}</g>`) + '</svg>';
    images.push(await sharp(Buffer.from(svg)).png().toBuffer());
  }
  const head = Buffer.alloc(6 + 16 * sizes.length);
  head.writeUInt16LE(1, 2);
  head.writeUInt16LE(sizes.length, 4);
  let at = head.length;
  images.forEach((b, i) => {
    const o = 6 + 16 * i;
    head[o] = head[o + 1] = sizes[i] % 256;
    head.writeUInt16LE(1, o + 4);
    head.writeUInt16LE(32, o + 6);
    head.writeUInt32LE(b.length, o + 8);
    head.writeUInt32LE(at, o + 12);
    at += b.length;
  });
  fs.writeFileSync(path.join(root, 'windows/app.ico'), Buffer.concat([head, ...images]));
  fs.writeFileSync(path.join(root, 'build/icon.png'), images[images.length - 1]);
})();
