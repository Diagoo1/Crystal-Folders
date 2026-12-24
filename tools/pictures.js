// Makes all pictures of docs\images from the built program: node tools/pictures.js
// Needs Windows, Chrome and ffmpeg. No window is shown.
const fs = require('fs'), os = require('os'), path = require('path'), { spawn, execFileSync } = require('child_process'), url = require('url');
const root = path.join(__dirname, '..'), docs = path.join(root, 'docs', 'images');
const raw = process.env.CF_RAW || path.join(os.tmpdir(), 'crystal-shots'), chrome = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const file = f => url.pathToFileURL(f).href, logo = file(path.join(root, 'src/Assets/logo.png')), font = file(path.join(root, '.github/badges/SidraPro-Bold.ttf'));
const run = (exe, args, env) => new Promise((ok, no) => { const p = spawn(exe, args, { env: { ...process.env, ...env } }); let t = ''; p.stdout.on('data', d => t += d); p.stderr.on('data', d => t += d); p.on('close', c => c ? no(new Error(t)) : ok(t)); });

const style = `@font-face{font-family:S;src:url(${font})}*{box-sizing:border-box;margin:0}html,body{background:transparent}
body{font-family:S;overflow:hidden;position:relative;color:#eef7fc}
.sky{background:radial-gradient(60% 75% at 12% 0,#1b5c86 0,transparent 70%),radial-gradient(55% 70% at 100% 100%,#26357c 0,transparent 72%),#0f1822}
svg.w{position:absolute;inset:0;width:100%;height:100%}img.s{position:absolute;filter:drop-shadow(0 18px 34px #0009)}
.foot{position:absolute;left:60px;right:60px;bottom:32px;height:42px;display:flex;align-items:center;justify-content:space-between;font-size:23px}
.foot div{display:flex;align-items:center;gap:13px}.foot img{height:35px}.by{color:#9fc3d8}.by b{color:#c3e2f3}.by i{color:#ff5d70;font-style:normal}`;
const waves = (w, h) => { let t = `<svg class="w" viewBox="0 0 ${w} ${h}" fill="none" stroke-width="1.3">`; for (let i = 0; i < 11; i++) t += `<path stroke="#4fb4e8" stroke-opacity="${.38 - i * .028}" d="M${-80 + i * 9} ${h} Q ${w * .16} ${h * .42 + i * 17} ${w * .5 - i * 12} ${h}"/><path stroke="#8a9cf0" stroke-opacity="${.38 - i * .028}" d="M${w * .62 + i * 12} ${h} Q ${w * .88} ${h * .26 + i * 19} ${w + 90 - i * 6} ${h * .98}"/>`; return t + '</svg>'; };
const foot = ar => `<div class="foot"${ar ? ' dir="rtl"' : ''}><div><img src="${logo}"><span>Crystal Folders</span></div><div class="by">${ar ? '<span>صُنع بكل <i>♥</i> بواسطة <b>طارق صادق</b></span>' : '<span>Made with <i>♥</i> by <b>Tarek Sadek</b></span>'}</div></div>`;
const page = (w, h, body) => `<!doctype html><meta charset="utf-8"><style>${style}</style><body style="width:${w}px;height:${h}px">${body}`;
const size = f => { const b = fs.readFileSync(f); return [b.readUInt32BE(16), b.readUInt32BE(20)]; };

async function shoot(name, w, h, html, target) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'crystal-frame-')), png = path.join(dir, 'a.png');
  fs.writeFileSync(path.join(dir, 'a.html'), html);
  await run(chrome, ['--headless=new', '--disable-gpu', '--allow-file-access-from-files', '--hide-scrollbars', '--default-background-color=00000000', `--user-data-dir=${dir}/p`, `--window-size=${w},${h}`, `--screenshot=${png}`, '--virtual-time-budget=4000', file(path.join(dir, 'a.html'))]);
  fs.mkdirSync(path.dirname(target), { recursive: true });
  if (target.endsWith('.png')) fs.copyFileSync(png, target); else execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', png, '-pix_fmt', 'yuvj444p', '-q:v', '3', target]);
  fs.rmSync(dir, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
const W = 1560, H = 1240;
function frame(shot, ar) {
  const [w, h] = size(shot), k = Math.min(1410 / w, 1050 / h, .705), iw = Math.round(w * k), ih = Math.round(h * k);
  return page(W, H, `<div class="sky" style="position:absolute;inset:0"></div>${waves(W, H)}<img class="s" src="${file(shot)}" style="width:${iw}px;left:${(W - iw) / 2}px;top:${50 + (1060 - ih) / 2}px">${foot(ar)}`);
}
function hero(l) {
  const w = 1720, h = 1080, ar = l === 'ar', side = x => ar ? `right:${x}px` : `left:${x}px`, shot = n => file(path.join(raw, `${l}-dark-${n}.png`));
  return page(w, h, `<div class="sky" style="position:absolute;inset:0"></div>${waves(w, h)}<img class="s" src="${shot('folders2')}" style="width:1170px;${side(60)};top:50px">
<img class="s" src="${shot('shapes-card')}" style="width:560px;${side(1125)};top:96px"><img class="s" src="${shot('colors-card')}" style="width:352px;${side(1300)};top:462px">${foot(ar)}`);
}
function themes(l) {
  const ar = l === 'ar', shot = t => file(path.join(raw, `${l}-${t}-folders2.png`));
  return page(W, H, `<div class="sky" style="position:absolute;inset:0"></div>${waves(W, H)}<img class="s" src="${shot('dark')}" style="width:1410px;left:75px;top:26px"><img class="s" src="${shot('light')}" style="width:1410px;left:75px;top:26px;clip-path:polygon(${ar ? '0 0,42% 0,58% 100%,0 100%' : '58% 0,100% 0,100% 100%,42% 100%'})">${foot(ar)}`);
}
const banner = page(1000, 420, `<div class="sky" style="position:absolute;inset:0;border-radius:44px;overflow:hidden">${waves(1000, 420)}<div style="position:absolute;inset:0;display:flex;align-items:center;justify-content:center;gap:46px"><img src="${logo}" style="height:176px"><span style="width:1px;height:170px;background:#ffffff40"></span><div style="font-size:84px;line-height:92px">Crystal<br>Folders</div></div></div>`);
const social = page(1280, 640, `<div class="sky" style="position:absolute;inset:0"></div>${waves(1280, 640)}<div style="position:absolute;left:70px;top:0;bottom:0;display:flex;flex-direction:column;justify-content:center;gap:26px"><img src="${logo}" style="width:120px"><div style="font-size:72px;line-height:78px">Crystal<br>Folders</div><div class="by" style="font-size:25px;line-height:36px">Give every folder<br>a look of its own</div></div><img class="s" src="${file(path.join(raw, 'en-dark-folders2.png'))}" style="width:850px;left:480px;top:62px">`);

(async () => {
  if (!process.env.CF_RAW) { // both languages in both themes
    fs.mkdirSync(raw, { recursive: true });
    await Promise.all(['en', 'ar'].flatMap(l => ['dark', 'light'].map(t => run('powershell.exe', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(__dirname, 'hidden.ps1'), path.join(__dirname, 'pictures.ps1'), '100'], { CF_LANG: l, CF_THEME: t, CF_OUT: raw }).then(r => { const e = path.join(raw, `error-${l}-${t}.txt`); if (fs.existsSync(e)) throw new Error(fs.readFileSync(e, 'utf8')); if (/timed out/.test(r)) throw new Error(r); }))));
  }
  const jobs = [['banner', 1000, 420, banner, path.join(docs, 'banner.png')], ['social', 1280, 640, social, path.join(docs, 'social.jpg')]];
  const list = { folders: 'folders2', marked: 'marked', suggest: 'suggest', shapes: 'shapes', colors: 'colors', letters: 'letters', symbols: 'symbols', adjust: 'adjust', inside: 'covers', compare: 'compare', library: 'library', converter: 'converter', history: 'history', menu: 'menu', settings: 'settings', about: 'about' };
  for (const l of ['en', 'ar']) {
    jobs.push(['hero', 1720, 1080, hero(l), path.join(docs, l, 'hero.jpg')], ['themes', W, H, themes(l), path.join(docs, l, 'themes.jpg')]);
    for (const [name, shot] of Object.entries(list)) jobs.push([name, W, H, frame(path.join(raw, `${l}-dark-${shot}.png`), l === 'ar'), path.join(docs, l, name + '.jpg')]);
  }
  await Promise.all([0, 1, 2, 3].map(async () => { for (let j; (j = jobs.shift());) await shoot(...j); }));
})().catch(e => { console.error(e.message); process.exit(1); });
