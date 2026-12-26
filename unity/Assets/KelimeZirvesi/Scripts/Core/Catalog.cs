// Cosmetics sold in the shop (port of src/core/catalog.ts).
using System.Collections.Generic;
using System.Linq;

namespace KelimeZirvesi.Core
{
    public enum Category { outfit, backpack, gear, skin, wheel, hero, landscape }

    public class Item
    {
        public string id; public Category cat; public int price;
        public string color, color2, extra;
        public Item(string id, Category cat, int price, string color, string color2 = null, string extra = null)
        { this.id = id; this.cat = cat; this.price = price; this.color = color; this.color2 = color2; this.extra = extra; }
    }

    public static class Catalog
    {
        public static readonly Category[] Categories = { Category.outfit, Category.backpack, Category.gear, Category.skin, Category.wheel };
        public static readonly Item[] Items = {
            new Item("outfit_red", Category.outfit, 0, "#d8432f", "#2d3e57"),
            new Item("outfit_blue", Category.outfit, 150, "#2f7fd8", "#253246"),
            new Item("outfit_green", Category.outfit, 200, "#2f9a5a", "#3b3226"),
            new Item("outfit_orange", Category.outfit, 250, "#f08a24", "#2b2b38"),
            new Item("outfit_purple", Category.outfit, 300, "#7a4fd0", "#22223a"),
            new Item("outfit_black", Category.outfit, 450, "#2a2d34", "#c9a227"),
            new Item("pack_classic", Category.backpack, 0, "#8a5a2b", "#5b3a1a"),
            new Item("pack_alpine", Category.backpack, 180, "#3567a8", "#e8e8e8"),
            new Item("pack_expedition", Category.backpack, 320, "#5d6b3a", "#c8b27a", "big"),
            new Item("pack_golden", Category.backpack, 800, "#e1b12c", "#a87b12"),
            new Item("gear_axe", Category.gear, 0, "#9aa4ad", null, "axe"),
            new Item("gear_rope", Category.gear, 120, "#e05a3a", null, "rope"),
            new Item("gear_lantern", Category.gear, 260, "#ffcf5a", null, "lantern"),
            new Item("gear_flag", Category.gear, 400, "#e63946", null, "flag"),
            new Item("skin_default", Category.skin, 0, "#f1c7a0", null, "beanie"),
            new Item("skin_ranger", Category.skin, 500, "#d9a77c", null, "ranger"),
            new Item("skin_explorer", Category.skin, 700, "#c98e62", null, "explorer"),
            new Item("skin_yeti", Category.skin, 1200, "#eef3f7", null, "yeti"),
            new Item("wheel_gold", Category.wheel, 0, "#ffd23f", "#e09a12"),
            new Item("wheel_ice", Category.wheel, 200, "#bfe9ff", "#4aa3d8"),
            new Item("wheel_emerald", Category.wheel, 300, "#7ee2a8", "#1f8f56"),
            new Item("wheel_ruby", Category.wheel, 350, "#ff8a8a", "#c0283c"),
            new Item("wheel_night", Category.wheel, 500, "#9aa8ff", "#3b3f8f"),
        };
        public static readonly Dictionary<Category, string> DefaultEquip = new Dictionary<Category, string> {
            { Category.outfit, "outfit_red" }, { Category.backpack, "pack_classic" }, { Category.gear, "gear_axe" },
            { Category.skin, "skin_default" }, { Category.wheel, "wheel_gold" },
        };
        public static Item Get(string id) => Items.FirstOrDefault(i => i.id == id) ?? Items[0];
    }
}
