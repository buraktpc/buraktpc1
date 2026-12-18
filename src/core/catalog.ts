// Cosmetics sold in the shop. Colours are consumed by the 3D climber and the wheel UI.
export type Category = 'outfit' | 'backpack' | 'gear' | 'skin' | 'wheel';
export interface Item {
  id: string;
  cat: Category;
  price: number;
  name: { tr: string; en: string };
  color: string;        // main colour (swatch)
  color2?: string;      // secondary colour
  extra?: string;       // variant key
}

export const ITEMS: Item[] = [
  { id: 'outfit_red', cat: 'outfit', price: 0, name: { tr: 'Kızıl Mont', en: 'Crimson Parka' }, color: '#d8432f', color2: '#2d3e57' },
  { id: 'outfit_blue', cat: 'outfit', price: 150, name: { tr: 'Buzul Mavisi', en: 'Glacier Blue' }, color: '#2f7fd8', color2: '#253246' },
  { id: 'outfit_green', cat: 'outfit', price: 200, name: { tr: 'Çam Yeşili', en: 'Pine Green' }, color: '#2f9a5a', color2: '#3b3226' },
  { id: 'outfit_orange', cat: 'outfit', price: 250, name: { tr: 'Gün Batımı', en: 'Sunset Orange' }, color: '#f08a24', color2: '#2b2b38' },
  { id: 'outfit_purple', cat: 'outfit', price: 300, name: { tr: 'Alacakaranlık', en: 'Twilight' }, color: '#7a4fd0', color2: '#22223a' },
  { id: 'outfit_black', cat: 'outfit', price: 450, name: { tr: 'Gece Zirvesi', en: 'Night Summit' }, color: '#2a2d34', color2: '#c9a227' },

  { id: 'pack_classic', cat: 'backpack', price: 0, name: { tr: 'Klasik Çanta', en: 'Classic Pack' }, color: '#8a5a2b', color2: '#5b3a1a' },
  { id: 'pack_alpine', cat: 'backpack', price: 180, name: { tr: 'Alp Çantası', en: 'Alpine Pack' }, color: '#3567a8', color2: '#e8e8e8' },
  { id: 'pack_expedition', cat: 'backpack', price: 320, name: { tr: 'Sefer Çantası', en: 'Expedition Pack' }, color: '#5d6b3a', color2: '#c8b27a', extra: 'big' },
  { id: 'pack_golden', cat: 'backpack', price: 800, name: { tr: 'Altın Çanta', en: 'Golden Pack' }, color: '#e1b12c', color2: '#a87b12' },

  { id: 'gear_axe', cat: 'gear', price: 0, name: { tr: 'Buz Kazması', en: 'Ice Axe' }, color: '#9aa4ad', extra: 'axe' },
  { id: 'gear_rope', cat: 'gear', price: 120, name: { tr: 'Tırmanış İpi', en: 'Climbing Rope' }, color: '#e05a3a', extra: 'rope' },
  { id: 'gear_lantern', cat: 'gear', price: 260, name: { tr: 'Fener', en: 'Lantern' }, color: '#ffcf5a', extra: 'lantern' },
  { id: 'gear_flag', cat: 'gear', price: 400, name: { tr: 'Zirve Bayrağı', en: 'Summit Flag' }, color: '#e63946', extra: 'flag' },

  { id: 'skin_default', cat: 'skin', price: 0, name: { tr: 'Dağcı', en: 'Mountaineer' }, color: '#f1c7a0', extra: 'beanie' },
  { id: 'skin_ranger', cat: 'skin', price: 500, name: { tr: 'Korucu', en: 'Ranger' }, color: '#d9a77c', extra: 'ranger' },
  { id: 'skin_explorer', cat: 'skin', price: 700, name: { tr: 'Kâşif', en: 'Explorer' }, color: '#c98e62', extra: 'explorer' },
  { id: 'skin_yeti', cat: 'skin', price: 1200, name: { tr: 'Yeti', en: 'Yeti' }, color: '#eef3f7', extra: 'yeti' },

  { id: 'wheel_gold', cat: 'wheel', price: 0, name: { tr: 'Altın', en: 'Gold' }, color: '#ffd23f', color2: '#e09a12' },
  { id: 'wheel_ice', cat: 'wheel', price: 200, name: { tr: 'Buz', en: 'Ice' }, color: '#bfe9ff', color2: '#4aa3d8' },
  { id: 'wheel_emerald', cat: 'wheel', price: 300, name: { tr: 'Zümrüt', en: 'Emerald' }, color: '#7ee2a8', color2: '#1f8f56' },
  { id: 'wheel_ruby', cat: 'wheel', price: 350, name: { tr: 'Yakut', en: 'Ruby' }, color: '#ff8a8a', color2: '#c0283c' },
  { id: 'wheel_night', cat: 'wheel', price: 500, name: { tr: 'Gece', en: 'Night' }, color: '#9aa8ff', color2: '#3b3f8f' },
];

export const DEFAULT_EQUIP: Record<Category, string> = {
  outfit: 'outfit_red', backpack: 'pack_classic', gear: 'gear_axe', skin: 'skin_default', wheel: 'wheel_gold',
};

export const item = (id: string): Item => ITEMS.find((i) => i.id === id) ?? ITEMS[0];
