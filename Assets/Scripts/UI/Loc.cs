using System.Collections.Generic;
using UnityEngine;

/// The game's second language. What is shown is still written in English in the code; Loc.T puts it into Chinese
/// where the player has chosen Chinese (Settings) and the words are known, and leaves it as it is otherwise.
/// A line that begins with a stat's name and goes on with a number ("Move Speed +3%") needs no entry of its own:
/// the name alone is put into Chinese.
/// The Chinese characters come from a font of their own: a TextMesh Pro font asset made from Noto Sans SC in the
/// editor and listed under Fallback Font Assets in the TMP Settings, so the Latin letters keep their own face.
public static partial class Loc
{
    private const string Key = "Language";
    private static int chinese = -1;

    public static bool Chinese
    {
        get { if (chinese < 0) chinese = PlayerPrefs.GetInt(Key, 0); return chinese == 1; }
        set { chinese = value ? 1 : 0; PlayerPrefs.SetInt(Key, chinese); PlayerPrefs.Save(); }
    }

    // The English of the words put on screen with Set, to say them again when the language changes.
    private static readonly Dictionary<TMPro.TMP_Text, string> Shown = new Dictionary<TMPro.TMP_Text, string>();

    /// Puts 'english' on 'text' in the language chosen, and remembers it: ApplyAll says it again after a change of language.
    public static void Set(TMPro.TMP_Text text, string english)
    {
        if (text == null) return;
        Shown[text] = english;
        text.text = T(english);
    }

    /// Says every remembered text again in the language chosen. With 'adopt', the other texts in the scene whose
    /// words are known (the ones a scene was saved with, such as the main menu's buttons) are taken in as well.
    public static void ApplyAll(bool adopt)
    {
        var gone = new List<TMPro.TMP_Text>();
        foreach (KeyValuePair<TMPro.TMP_Text, string> s in Shown) if (s.Key == null) gone.Add(s.Key);
        foreach (TMPro.TMP_Text g in gone) Shown.Remove(g);

        foreach (TMPro.TMP_Text text in Object.FindObjectsOfType<TMPro.TMP_Text>(true))
        {
            string english;
            if (Shown.TryGetValue(text, out english)) text.text = T(english);
            else if (adopt && !string.IsNullOrEmpty(text.text) && InChinese(text.text) != text.text) Set(text, text.text);
        }
    }

    /// 'english' in the language the player has chosen.
    public static string T(string english)
    {
        return Chinese ? InChinese(english) : english;
    }

    private static string InChinese(string english)
    {
        if (string.IsNullOrEmpty(english)) return english;
        string known;
        if (Words.TryGetValue(english, out known)) return known;
        if (Skills.TryGetValue(english, out known)) return known;
        if (Story.TryGetValue(english, out known)) return known;
        // "Move Speed +3%": the stat's name, then the number as it stands.
        for (int i = 0; i < Stats.Length; i += 2)
        {
            string name = Stats[i];
            if (english.Length > name.Length + 1 && english.StartsWith(name) && english[name.Length] == ' ')
            {
                char next = english[name.Length + 1];
                if (next == '+' || next == '-' || char.IsDigit(next)) return Stats[i + 1] + english.Substring(name.Length);
            }
            if (english == name) return Stats[i + 1];
        }
        return ByPattern(english) ?? english;
    }

    // (longer names first: "Damage Taken" before "Damage")
    private static readonly string[] Stats =
    {
        "Damage Taken", "受到伤害",
        "Enemy Damage", "敌人伤害",
        "Enemy Speed", "敌人移速",
        "Crit Chance", "暴击率",
        "Crit Damage", "暴击伤害",
        "Skill Cooldown", "技能冷却",
        "Skill Area", "技能范围",
        "Pollution Rate", "污染速度",
        "Pickup Range", "拾取范围",
        "Move Speed", "移速",
        "Stored HP", "储存生命",
        "HP Regen", "生命恢复",
        "Max HP", "最大生命",
        "XP Gain", "经验获取",
        "Gem XP", "宝石经验",
        "Item swaps", "道具刷新",
        "Invincibility", "无敌时间",
        "Enemies", "敌人数量",
        "Damage", "伤害",
        "Attack", "攻击力",
        "Dodge", "闪避",
        "Gems", "宝石数量",
        "Level", "等级",
        "HP", "生命",
        "XP", "经验",
    };

    private static readonly Dictionary<string, string> Words = new Dictionary<string, string>
    {
        { "Every 5 s a fuel bottle is thrown", "每 5 秒投掷一个燃油瓶" },
        { "It burns 3 s for 20 damage a second", "燃烧 3 秒，每秒 20 伤害" },
        { "Each one more: 20% more often", "每多一个：投掷频率 +20%" },
        { "Damage +15% vs enemies above 70% HP", "对生命高于 70% 的敌人伤害 +15%" },
        { "Damage +20% vs enemies above 70% HP", "对生命高于 70% 的敌人伤害 +20%" },
        { "+1% per other Tissue", "每多一张纸巾再 +1%" },
        { "Offer chance +5% per Tissue", "每张纸巾使其出现率 +5%" },
        { "-2% every 30 s (min +8%)", "每 30 秒 -2%（最低 +8%）" },
        { "Pollution over 200: Damage +8%", "污染总和超过 200：伤害 +8%" },
        { "Otherwise: Damage Taken -8%", "否则：受到伤害 -8%" },
        { "+1% Dodge per 2% Move Speed gained", "每获得 2% 移速，闪避 +1%" },
        { "On hit: Enemy Speed -5% for 2 s", "命中时：敌人移速 -5%，持续 2 秒" },
        { "On hit: Enemy Speed -8% for 3 s", "命中时：敌人移速 -8%，持续 3 秒" },
        { "Each Gem stores +1 HP (max 20% HP)", "每颗宝石储存 +1 生命（上限为最大生命的 20%）" },
        { "Stored HP is lost first", "受伤时先扣储存生命" },
        { "Attack +1 per 15 highest pollution (max +3)", "最高污染值每 15 点攻击力 +1（上限 +3）" },
        { "Pairs with Clean Handkerchief", "可与干净手帕合成" },
        { "Damage Taken -2% per 5 lowest pollution (max -6%)", "最低污染值每 5 点受到伤害 -2%（上限 -6%）" },
        { "Pairs with Dirty Handkerchief", "可与肮脏手帕合成" },
        { "Dirty + Clean Handkerchief in one", "肮脏手帕与干净手帕合二为一" },
        { "Both count double", "两者效果翻倍" },
        { "Kept until used", "保留到用完为止" },
        { "Gain 3 items: Common, Rare and Epic", "获得 3 个道具：普通、稀有、史诗各一" },
        { "Then reach in up to 3 more times", "之后最多可再探索 3 次" },
        { "40% of reaches: Useless Scrap", "每次探索 40% 得到无用的废料" },
        { "A random stat 8% worse", "随机一项属性变差 8%" },
        { "Crit Chance over 35% adds to Crit Damage", "超过 35% 的暴击率转为暴击伤害" },
        { "Crit Chance locked at 35%", "暴击率锁定为 35%" },
        { "All stats +3%", "所有属性 +3%" },
        { "Can exceed limits", "可突破上限" },
        { "Sustainable skills offered more", "可持续技能更常出现" },
        { "Start with a random item", "开局携带一个随机道具" },
        { "Item swaps +1 on every card", "每张道具卡刷新 +1" },
        { "Skill card swaps +1", "技能卡刷新 +1" },
        { "Level up: heal 10% of Max HP", "升级时回复 10% 最大生命" },
        { "Rare and Epic items twice as likely", "稀有和史诗道具出现率翻倍" },
        { "Chests appear more often", "宝箱更常出现" },
        { "Vacuum Cleaner", "吸尘器" },
        { "Fuel Bottle", "燃油瓶" },
        { "Face Mask", "口罩" },
        { "Antibiotics", "抗生素" },
        { "Adrenaline", "肾上腺素" },
        { "Energy Drink", "能量饮料" },
        { "Sample Tube", "样本试管" },
        { "Glue Trap", "粘鼠板" },
        { "Eco Poster", "环保海报" },
        { "Disinfectant", "消毒剂" },
        { "Trash Bag", "垃圾袋" },
        { "Rusty Nail", "生锈的钉子" },
        { "Megaphone", "大声公" },
        { "Petri Dish", "培养皿" },
        { "Old Sneakers", "破旧球鞋" },
        { "Used Battery", "废电池" },
        { "Spray Can", "喷雾罐" },
        { "Withered Flower", "枯萎的小花" },
        { "Cactus", "仙人掌" },
        { "Banana Peel", "香蕉皮" },
        { "Mok's Rotten Egg", "Mok的臭蛋" },
        { "Tissue", "纸巾" },
        { "Expired Perfume", "过期香水" },
        { "Wine Glass", "高脚杯" },
        { "Spring", "弹簧" },
        { "Small Hammer", "小锤子" },
        { "Sledgehammer", "大锤" },
        { "Power Bank", "充电宝" },
        { "Deodorant", "除臭剂" },
        { "Mercury", "水银" },
        { "Thermometer", "温度计" },
        { "Cushion", "坐垫" },
        { "Wallet", "钱包" },
        { "Cockroach", "蟑螂" },
        { "Mosquito", "蚊子" },
        { "Stray Hair", "毛发" },
        { "Wig", "假发" },
        { "Eco Bag", "环保袋" },
        { "Plastic Bag", "塑料袋" },
        { "Basket", "篮子" },
        { "Mushroom", "蘑菇" },
        { "Bubble Gum", "泡泡糖" },
        { "Cleaning Brush", "清洁刷" },
        { "Soap", "肥皂" },
        { "Potted Plant", "盆栽" },
        { "Dirty Handkerchief", "肮脏手帕" },
        { "Clean Handkerchief", "干净手帕" },
        { "Schrodinger's Handkerchief", "薛定谔的手帕" },
        { "Haystack", "干草堆" },
        { "Seed Packet", "袋装种子" },
        { "Boulder", "大石块" },
        { "Earthworm", "蚯蚓" },
        { "Sandpaper", "砂纸" },
        { "Clay", "粘土" },
        { "Cement Brick", "水泥砖" },
        { "Clockwork", "发条装置" },
        { "Playing Cards", "扑克牌" },
        { "Jonathan's Pocket", "Jonathan的口袋" },
        { "Useless Scrap", "无用的废料" },
        { "Yuu's Fist", "Yuu的拳头" },
        { "Jeff's Ember Soul", "Jeff的余烬魂魄" },
        { "Cowboy", "牛仔" },
        { "Juggernaut", "重装" },
        { "Windrunner", "疾风" },
        { "Purifier", "净化者" },
        { "Overclocker", "超频" },
        { "Scavenger", "拾荒者" },
        { "Scholar", "学者" },
        { "Brawler", "斗士" },
        { "Medic", "医者" },
        { "Giant Slayer", "巨人杀手" },
        { "Wide Reach", "广域" },
        { "Trapper", "陷阱师" },
        { "Glass Cannon", "玻璃大炮" },
        { "Lucky", "幸运儿" },
        { "Iron Will", "钢铁意志" },
        { "COMMON", "普通" },
        { "RARE", "稀有" },
        { "EPIC", "史诗" },
        { "UNIQUE", "独特" },
        { "NEW", "新" },
        { "YOU HAVE", "已有" },
        { "CHOOSE ONE", "选择一个" },
        { "ITEM", "道具" },
        { "CLICK A CARD", "点击卡片选择" },
        { "R TO SWAP ALL", "按 R 全部刷新" },
        { "LEFT", "次" },
        { "JONATHAN'S POCKET  -  YOU FOUND", "Jonathan的口袋  -  你找到了" },
        { "E TO REACH IN AGAIN", "按 E 继续探索" },
        { "SPACE TO CLOSE THE POCKET", "按空格合上口袋" },
        { "SPACE TO GO ON", "按空格继续" },
        { "THE POCKET IS EMPTY", "口袋空了" },
        { "USELESS SCRAP", "无用的废料" },
        { "YOU FOUND", "你找到了" },
        { "Chest opened", "打开宝箱" },
        { "Milestone", "里程碑" },
        { "Item", "道具" },
        { "Altar repaired", "祭坛修复" },
        { "Source purified", "污染源净化" },
        { "CHOOSE", "选择" },
        { "TALENTS", "个天赋" },
        { "MORE", "个" },
        { "START", "开始" },
        { "TALENTS:", "天赋：" },
        { "TALENT", "天赋" },
        { "CHOOSE UP TO", "选择最多" },
        { "ENTER", "进入" },
        { "STATS", "属性" },
        { "Language", "语言" },
        { "Music", "音乐" },
        { "Sound effects", "音效" },
        { "Fullscreen", "全屏" },
        { "On", "开" },
        { "Off", "关" },
        { "Back", "返回" },
        { "SETTINGS", "设置" },
        { "CONTROLS", "操作" },
    };
}
