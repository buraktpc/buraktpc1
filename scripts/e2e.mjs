// End-to-end check in a real browser (Playwright + Chromium):
// plays levels by dragging across the wheel, checks climbing, wrong words,
// hints, level completion, unlocking, saving, map/menu screens and the TR language.
//   npm run dev  (in another shell)   then   npm run e2e [-- --shots <dir>]
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
let chromium;
try { ({ chromium } = await import('playwright')); } catch { ({ chromium } = require('playwright')); }

const URL = process.env.URL ?? 'http://localhost:5173/';
const shotsIdx = process.argv.indexOf('--shots');
const SHOTS = shotsIdx > 0 ? process.argv[shotsIdx + 1] : null;
const fail = (m) => { console.error('✗', m); process.exitCode = 1; };
const ok = (m) => console.log('✓', m);

const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
const errors = [];

async function run(viewport, label) {
  const ctx = await browser.newContext({ viewport, deviceScaleFactor: 1, locale: 'tr-TR', hasTouch: false });
  const p = await ctx.newPage();
  p.on('pageerror', (e) => errors.push(`${label}: ${e.message}`));
  p.on('console', (m) => { if (m.type() === 'error') errors.push(`${label}: ${m.text()}`); });
  const shot = async (n) => { if (SHOTS) await p.screenshot({ path: `${SHOTS}/${label}-${n}.png` }); };
  await p.goto(URL);
  await p.waitForSelector('[data-testid=menu]', { timeout: 120000 });
  await p.waitForTimeout(1200);
  // The software GPU in CI is slow: only the phone run renders with full effects.
  if (label !== 'phone') await p.evaluate(() => window.__game.app.stage.setQuality('low'));
  const login = p.locator('[data-testid=login] .btn');
  if (await login.count()) { await login.click(); ok('daily login reward claimed'); }
  await p.waitForTimeout(400);
  const lang = await p.evaluate(() => window.__game.app.store.data.lang);
  lang === 'tr' ? ok('Turkish locale detected') : fail(`expected tr, got ${lang}`);
  await shot('menu');

  const state = () => p.evaluate(() => { const g = window.__game.app.game.game; return { words: g.words, found: g.found, climbed: g.climbed, hearts: g.hearts, complete: g.complete, letters: g.level.letters }; });

  async function dragWord(word) {
    const pts = await p.evaluate((w) => {
      const used = new Set();
      return [...w].map((ch) => {
        const el = [...document.querySelectorAll('.wl')].find((e) => e.dataset.letter === ch && !used.has(e.dataset.slot));
        used.add(el.dataset.slot);
        const r = el.getBoundingClientRect();
        return [r.left + r.width / 2, r.top + r.height / 2];
      });
    }, word);
    await p.mouse.move(pts[0][0], pts[0][1]);
    await p.mouse.down();
    for (const [x, y] of pts.slice(1)) await p.mouse.move(x, y, { steps: 6 });
    await p.mouse.up();
  }
  async function tapWord(word) {
    const used = new Set();
    for (const ch of word) {
      const slot = await p.evaluate(([c, u]) => [...document.querySelectorAll('.wl')].find((e) => e.dataset.letter === c && !u.includes(e.dataset.slot)).dataset.slot, [ch, [...used]]);
      used.add(slot);
      const box = await p.locator(`.wl[data-slot="${slot}"]`).boundingBox();
      await p.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
    }
    await p.click('.round-btn.submit');
  }
  async function waitIdle() { await p.waitForFunction(() => !window.__game.app.stage.climber.busy, null, { timeout: 240000 }); }

  // ---- level 1 -------------------------------------------------------
  await p.click('[data-testid=play]', { force: true });
  await p.waitForSelector('[data-testid=game]');
  await p.waitForTimeout(800);
  if (await p.locator('[data-testid=tutorial] .btn').count()) { await p.click('[data-testid=tutorial] .btn'); ok('tutorial shown and dismissed'); }
  await shot('level1-start');
  let s = await state();
  // wrong word costs a heart, climber does not move
  const wrong = s.letters.slice(0, 3).join('');
  const isTarget = s.words.includes(wrong) || (await p.evaluate((w) => window.__game.app.game.game.level.bonus.includes(w), wrong));
  if (!isTarget) {
    await dragWord(wrong);
    await p.waitForTimeout(300);
    const s2 = await state();
    s2.hearts === s.hearts - 1 && s2.climbed === -1 ? ok('wrong word costs a heart, no climb') : fail(`wrong word handling ${JSON.stringify(s2)}`);
    await shot('level1-wrong');
  }
  // solve top word first → climber must wait
  if (s.words.length >= 2) {
    await dragWord(s.words[1]);
    await p.waitForTimeout(400);
    s = await state();
    s.found[1] && s.climbed === -1 ? ok('higher rung filled, climber waits for gap') : fail('out-of-order rung');
  }
  await tapWord(s.words[0]);
  await p.waitForTimeout(300);
  await waitIdle();
  s = await state();
  s.climbed >= 0 ? ok(`climbed to rung ${s.climbed} via tap mode`) : fail('did not climb');
  await shot('level1-climbed');
  for (let i = 0; i < s.words.length; i++) if (!s.found[i]) { await dragWord(s.words[i]); await p.waitForTimeout(200); }
  await p.waitForSelector('[data-testid=complete]', { timeout: 240000 });
  ok('level 1 complete dialog');
  (await p.locator('[data-testid=complete] [data-testid=time]').count()) ? ok('completion shows time and best time') : fail('no time on completion');
  (await p.evaluate(() => Object.keys(window.__game.app.store.data.bestTimes).length)) > 0 ? ok('best time saved') : fail('best time not saved');
  await p.waitForTimeout(1200);
  await shot('level1-complete');
  const saved = await p.evaluate(() => JSON.parse(localStorage.getItem('kelime-zirvesi-save-v1')).stars.tr[1]);
  saved >= 1 ? ok(`progress saved (${saved}★)`) : fail('stars not saved');

  // ---- level 2 with hints -------------------------------------------------
  await p.click('[data-testid=next]');
  await p.waitForTimeout(800);
  if (await p.locator('[data-testid=tutorial] .btn').count()) await p.click('[data-testid=tutorial] .btn');
  await p.click('[data-testid=hint]');
  await p.click('[data-testid=hint-first] .btn.primary');
  await p.waitForTimeout(300);
  let rev = await p.evaluate(() => window.__game.app.game.game.revealed[0].has(0));
  rev ? ok('first-letter hint revealed') : fail('first-letter hint');
  await p.click('[data-testid=hint]');
  await p.click('[data-testid=hint-solve] .btn.primary');
  await p.waitForTimeout(300);
  await waitIdle();
  s = await state();
  s.found[0] && s.climbed === 0 ? ok('auto-complete hint solved rung and climbed') : fail('solve hint');
  await shot('level2-hint');
  for (let i = 0; i < s.words.length; i++) if (!s.found[i]) { await dragWord(s.words[i]); await p.waitForTimeout(150); }
  await p.waitForSelector('[data-testid=complete]', { timeout: 240000 });
  ok('level 2 complete');

  // ---- jump to a later world to check rendering --------------------------
  for (const lvl of [13, 25, 37, 49, 60]) {
    await p.evaluate((n) => { document.querySelector('.modal-back')?.remove(); window.__game.app.play(n); }, lvl);
    await p.waitForTimeout(1500);
    const st = await state();
    await dragWord(st.words[0]);
    await p.waitForTimeout(200);
    await waitIdle();
    await shot(`level${lvl}`);
    (await state()).climbed === 0 ? ok(`level ${lvl} (world ${Math.ceil(lvl / 12)}) playable`) : fail(`level ${lvl}`);
  }

  // ---- fail flow ----------------------------------------------------------
  await p.evaluate(() => window.__game.app.play(3));
  await p.waitForTimeout(800);
  if (await p.locator('[data-testid=tutorial] .btn').count()) await p.click('[data-testid=tutorial] .btn');
  await p.evaluate(() => { const g = window.__game.app.game; g.game.hearts = 1; g.submit('zzzz'); });
  await p.waitForSelector('[data-testid=fail]', { timeout: 5000 });
  ok('out of hearts → fail dialog');
  await shot('fail');
  await p.click('[data-testid=fail] .btn.primary');
  await p.waitForFunction(() => window.__game.app.game.game.hearts === 1, null, { timeout: 60000 }).catch(() => {});
  (await state()).hearts === 1 ? ok('rewarded ad revived with +1 heart') : fail('revive');

  // ---- meta screens --------------------------------------------------------
  for (const scr of ['map', 'shop', 'quests', 'achievements', 'stats', 'collection', 'settings']) {
    await p.evaluate((n) => window.__game.app.open(n), scr);
    await p.waitForTimeout(500);
    await shot(scr);
  }
  const unlocked = await p.locator('.node.current').getAttribute('data-level').catch(() => null);
  await p.evaluate(() => window.__game.app.open('map'));
  await p.waitForTimeout(300);
  const cur = await p.locator('.node.current').getAttribute('data-level');
  cur === '3' ? ok('map shows level 3 as current') : fail(`map current = ${cur} (${unlocked})`);
  // switch to English and back
  await p.evaluate(() => window.__game.app.open('settings'));
  const uiDefault = await p.evaluate(() => document.documentElement.lang);
  uiDefault === 'tr' ? ok('interface defaults to Turkish') : fail(`ui lang ${uiDefault}`);
  // one language setting: interface and words switch together
  await p.selectOption('[data-testid=lang]', 'en');
  await p.waitForTimeout(600);
  const title = await p.locator('[data-testid=settings] h1').first().textContent().catch(() => '');
  /Settings/i.test(title ?? '') ? ok('interface switches to English') : fail(`ui title ${title}`);
  const en = await p.evaluate(() => { const d = window.__game.app.store.data; return d.lang === 'en' && d.uiLang === 'en' && window.__game.app.store.unlocked('en') === 1; });
  en ? ok('English interface plays English words with own progress') : fail('lang progress');
  for (const l of ['de', 'es', 'fr', 'it', 'pt', 'nl', 'pl']) {
    await p.selectOption('[data-testid=lang]', l);
    await p.waitForTimeout(300);
    const both = await p.evaluate(() => { const a = window.__game.app; a.play(1); const w = a.game.game.words; a.open('settings'); return [a.store.data.lang, a.store.data.uiLang, document.documentElement.lang, w.join(',')]; });
    both[0] === l && both[1] === l && both[2] === l ? ok(`${l}: interface and words match (${both[3]})`) : fail(`${l} mismatch ${both}`);
  }
  await p.selectOption('[data-testid=lang]', 'tr');
  await p.waitForTimeout(400);
  await ctx.close();
}

// ONLY=phone,tablet runs a subset of the screen sizes
const only = process.env.ONLY?.split(',');
const sizes = [[{ width: 390, height: 844 }, 'phone'], [{ width: 360, height: 640 }, 'small'], [{ width: 768, height: 1024 }, 'tablet']];
for (const [vp, label] of sizes) if (!only || only.includes(label)) await run(vp, label);
await browser.close();
if (errors.length) { console.error(errors.join('\n')); process.exitCode = 1; }
console.log(process.exitCode ? 'E2E FAILED' : 'E2E PASSED');
