using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The little pictures that stand for the player's stats (Resources/StatIcons), and how they are put before a line
/// of text: on the pause screen's list of stats, on an item's card, on a skill's card. An icon is cyan where the
/// line is good for the player, red where it is bad, white where it is neither.
public static class StatIcons
{
    public enum Stat { None = -1, Xp, Hp, Regen, DamageTaken, Dodge, MoveSpeed, Cooldown, Area, Damage, Attack, CritChance, CritDamage, XpGain, Pickup, Enemies, EnemyDamage, EnemySpeed, Pollution, Level }

    public struct Mark
    {
        public Stat stat;
        public Color colour;
        public Mark(Stat stat, Color colour) { this.stat = stat; this.colour = colour; }
    }

    public static readonly Color Good = new Color(0.18f, 0.96f, 0.705f), Bad = new Color(1f, 0.42f, 0.42f), Plain = new Color(0.86f, 0.9f, 0.9f);
    /// Put at the start of a line of text that is to have an icon: the room the icon stands in.
    public const string Room = "<space=1.45em>";

    private static readonly Dictionary<Stat, Sprite> sprites = new Dictionary<Stat, Sprite>();

    public static Sprite Of(Stat stat)
    {
        if (stat == Stat.None) return null;
        Sprite made;
        if (sprites.TryGetValue(stat, out made) && made != null) return made;
        Texture2D t = Resources.Load<Texture2D>("StatIcons/" + stat);
        made = t != null ? Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
        sprites[stat] = made;
        return made;
    }

    /// The colour for a stat that stands 'better' above (or below) where it began: cyan, red, or white at 0.
    public static Color ColourOf(float better)
    {
        return better > 0.0005f ? Good : better < -0.0005f ? Bad : Plain;
    }

    /// The stat a line of an item's or a skill's text speaks of (None if it speaks of none).
    public static Stat Find(string line)
    {
        if (string.IsNullOrEmpty(line)) return Stat.None;
        string s = line.ToLowerInvariant();
        // (the same in Chinese: a skill's words are already in the player's language when they come here)
        if (s.Contains("\u53d7\u5230\u4f24\u5bb3")) return Stat.DamageTaken;                                   // 受到伤害
        if (s.Contains("\u66b4\u51fb\u7387")) return Stat.CritChance;                                           // 暴击率
        if (s.Contains("\u66b4\u51fb\u4f24\u5bb3")) return Stat.CritDamage;                                    // 暴击伤害
        if (s.StartsWith("\u4f24\u5bb3 ")) return Stat.Damage;                                                   // 伤害 ...
        if (s.StartsWith("\u6700\u5927\u751f\u547d")) return Stat.Hp;                                          // 最大生命
        if (s.StartsWith("\u751f\u547d\u6062\u590d")) return Stat.Regen;                                       // 生命恢复
        if (s.StartsWith("\u95ea\u907f")) return Stat.Dodge;                                                     // 闪避
        if (s.StartsWith("\u79fb\u901f")) return Stat.MoveSpeed;                                                 // 移速
        if (s.StartsWith("\u6280\u80fd\u51b7\u5374")) return Stat.Cooldown;                                    // 技能冷却
        if (s.StartsWith("\u62fe\u53d6\u8303\u56f4")) return Stat.Pickup;                                      // 拾取范围
        if (s.StartsWith("level ") || s.StartsWith("level up")) return Stat.Level;
        if (s.Contains("enemy damage")) return Stat.EnemyDamage;
        if (s.Contains("enemy speed") || s.Contains("enemies move") || s.Contains("slow enemies")) return Stat.EnemySpeed;
        if (s.StartsWith("enemies ")) return Stat.Enemies;
        if (s.Contains("pollution rate") || s.Contains("pollution rises")) return Stat.Pollution;
        if (s.Contains("critical chance") || s.Contains("crit chance")) return Stat.CritChance;
        if (s.Contains("critical damage") || s.Contains("critical hit")) return Stat.CritDamage;
        if (s.Contains("damage taken")) return Stat.DamageTaken;
        if (s.StartsWith("attack ") || s.Contains("every hit deals")) return Stat.Attack;
        if (s.StartsWith("damage ") || s.Contains(": damage ") || s.Contains("all damage") || s.Contains("damage to enemies")) return Stat.Damage;
        if (s.Contains("max hp") && !s.Contains("heal") && !s.Contains("regen")) return Stat.Hp;
        if (s.Contains("heal") || s.Contains("regen")) return Stat.Regen;
        if (s.Contains("dodge")) return Stat.Dodge;
        if (s.Contains("move speed") && !s.Contains("enem")) return Stat.MoveSpeed;
        if (s.Contains("cooldown")) return Stat.Cooldown;
        if (s.Contains("skill area")) return Stat.Area;
        if (s.Contains("pickup range")) return Stat.Pickup;
        if (s.Contains("experience") || s.Contains("xp gain") || s.Contains("gem xp") || s.Contains(" xp")) return Stat.XpGain;
        if (s.Contains("gems") || s.Contains("each gem")) return Stat.Xp;
        return Stat.None;
    }

    /// Is a line of a skill's text good for the player? (More of a stat is, but for cooldowns and damage taken.)
    public static bool IsGood(string line, Stat stat)
    {
        int plus = line.IndexOf('+'), minus = line.IndexOf('-');
        bool less = minus >= 0 && (plus < 0 || minus < plus);
        bool lessIsGood = stat == Stat.Cooldown || stat == Stat.DamageTaken;
        return less == lessIsGood;
    }

    /// An item's lines for a card - gains in cyan, losses in red, a line each - with room left for an icon where a
    /// line speaks of a stat. 'marks' gets an entry for every line (for Place).
    public static string Lines(string[] gains, string[] losses, List<Mark> marks)
    {
        var sb = new System.Text.StringBuilder();
        marks.Clear();
        for (int pass = 0; pass < 2; pass++)
            foreach (string line in pass == 0 ? gains : losses)
            {
                Stat stat = Find(line);
                marks.Add(new Mark(stat, pass == 0 ? Good : Bad));
                if (sb.Length > 0) sb.Append('\n');
                if (stat != Stat.None) sb.Append(Room);
                sb.Append("<color=").Append(pass == 0 ? ItemSystem.Item.GainColour : ItemSystem.Item.LossColour).Append('>').Append(Loc.T(line)).Append("</color>");
            }
        return sb.ToString();
    }

    /// Puts each mark's icon before its line of 'text' (marks[i] is for the text's i-th line as written: a line that
    /// wraps is still one). The line must begin with Room. Icons from an earlier call are used again or put away.
    /// 'scale': the icons' size beside the usual (which is a little over the letters' height).
    public static void Place(TMP_Text text, IList<Mark> marks, float scale = 1f)
    {
        if (text == null) return;
        var icons = new List<Image>();
        foreach (Transform child in text.transform)
            if (child.name == "StatIcon") icons.Add(child.GetComponent<Image>());
        int used = 0;

        if (marks != null && marks.Count > 0 && text.gameObject.activeInHierarchy)
        {
            text.ForceMeshUpdate();
            TMP_TextInfo info = text.textInfo;
            int line = 0;
            bool first = true;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (c.character == '\n') { line++; first = true; continue; }
                if (!first || !c.isVisible) continue;
                first = false;
                if (line >= marks.Count || marks[line].stat == Stat.None) continue;
                Sprite sprite = Of(marks[line].stat);
                if (sprite == null) continue;

                Image icon;
                if (used < icons.Count) icon = icons[used];
                else
                {
                    var go = new GameObject("StatIcon", typeof(RectTransform));
                    go.transform.SetParent(text.transform, false);
                    icon = go.AddComponent<Image>();
                    icon.raycastTarget = false;
                    icons.Add(icon);
                }
                used++;
                TMP_LineInfo on = info.lineInfo[c.lineNumber];
                float size = c.pointSize * 1.15f * scale;
                RectTransform rt = icon.rectTransform;
                rt.anchorMin = rt.anchorMax = text.rectTransform.pivot;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(c.bottomLeft.x - c.pointSize * 1.15f * 0.72f, (on.ascender + on.descender) * 0.5f);
                icon.sprite = sprite;
                icon.color = marks[line].colour;
                icon.gameObject.SetActive(true);
            }
        }
        for (int i = used; i < icons.Count; i++) icons[i].gameObject.SetActive(false);
    }
}
