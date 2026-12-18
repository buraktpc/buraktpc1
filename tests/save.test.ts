import { describe, expect, it } from 'vitest';
import { SaveStore, migrate } from '../src/core/save';
import { Rewards } from '../src/app/rewards';

class Mem { m = new Map<string, string>(); getItem(k: string) { return this.m.get(k) ?? null; } setItem(k: string, v: string) { this.m.set(k, v); } removeItem(k: string) { this.m.delete(k); } }

describe('save + rewards', () => {
  it('persists, unlocks levels sequentially and keeps best stars', () => {
    const mem = new Mem();
    const s = new SaveStore(mem);
    const r = new Rewards(s);
    expect(s.unlocked('tr')).toBe(1);
    const c1 = r.levelComplete('tr', 1, 2, 3);
    expect(c1.firstClear).toBe(true);
    r.levelComplete('tr', 1, 1, 3);
    expect(s.data.stars.tr[1]).toBe(2);
    r.levelComplete('tr', 2, 3, 3);
    expect(s.unlocked('tr')).toBe(3);
    expect(s.unlocked('en')).toBe(1);
    s.flush();
    const again = new SaveStore(mem);
    expect(again.unlocked('tr')).toBe(3);
    expect(again.data.coins).toBe(s.data.coins);
    expect(again.data.achievements).toContain('first_step');
  });

  it('round-trips the transfer code and rejects tampering', () => {
    const s = new SaveStore(new Mem());
    s.update((d) => { d.coins = 777; d.stars.en[1] = 3; });
    const code = s.exportCode();
    const t = new SaveStore(new Mem());
    expect(t.importCode(code)).toBe(true);
    expect(t.data.coins).toBe(777);
    expect(t.importCode(code.slice(0, -4) + 'AAAA')).toBe(false);
    expect(t.importCode('garbage')).toBe(false);
  });

  it('migrates partial saves', () => {
    const d = migrate({ coins: 5, settings: { music: false } });
    expect(d.coins).toBe(5);
    expect(d.settings).toMatchObject({ music: false, sfx: true, vibration: true });
    expect(['high', 'low']).toContain(d.settings.quality);
    expect(d.uiLang).toBe('tr');
    expect(migrate({ lang: 'en', uiLang: 'de' }).lang).toBe('de'); // words follow the interface
    expect(d.lang).toBe('tr');
    expect(d.owned).toContain('outfit_red');
  });

  it('buys, equips and refuses purchases without coins', () => {
    const s = new SaveStore(new Mem());
    const r = new Rewards(s);
    s.update((d) => { d.coins = 160; });
    expect(r.buy('outfit_blue')).toBe(true);
    expect(s.data.equipped.outfit).toBe('outfit_blue');
    expect(r.buy('skin_yeti')).toBe(false);
    expect(s.data.coins).toBe(10 + 50); // 160 - 150 + 'shopper' achievement reward
  });

  it('daily login streak and chest rewards are claimable once', () => {
    const s = new SaveStore(new Mem());
    const r = new Rewards(s);
    expect(r.loginAvailable()).toBe(0);
    expect(r.claimLogin()).toBe(25);
    expect(r.loginAvailable()).toBe(-1);
    expect(r.claimChest('tr', 1).coins).toBeGreaterThan(0);
    expect(r.claimChest('tr', 1).coins).toBe(0);
  });
});
