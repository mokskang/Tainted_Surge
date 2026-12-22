using System.Globalization;
using System.Text;
using UnityEngine;

/// The four pollution meters. The order is meaningful: it is the index into
/// PollutionManager's value array and the order the HUD rows are drawn in.
public enum PollutionType { Air, Water, Waste, Soil }

/// One pollution effect of a skill, e.g. "Waste +8" or "Soil -10". A skill
/// carries a list of these: picking the skill applies them to the real
/// meters, and the same list is turned into the text shown on the card, so
/// the card can never disagree with what the skill actually does.
[System.Serializable]
public struct PollutionChange
{
    public PollutionType type;
    public float amount;

    public PollutionChange(PollutionType type, float amount)
    {
        this.type = type;
        this.amount = amount;
    }

    /// Card / Codex text, e.g. "Air +5 / Waste +5".
    public static string Describe(PollutionChange[] changes)
    {
        if (changes == null || changes.Length == 0) return Loc.T("No pollution change");

        var sb = new StringBuilder();
        for (int i = 0; i < changes.Length; i++)
        {
            if (i > 0) sb.Append(" / ");
            sb.Append(Loc.T(changes[i].type.ToString()));   // (the type's name in the language chosen)
            sb.Append(changes[i].amount >= 0f ? " +" : " -");
            sb.Append(Mathf.Abs(changes[i].amount).ToString("0.#", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}

/// One colour per pollution type, shared by the HUD, the screen tint, the
/// boss bar and the enemy families, so a colour always means the same meter.
/// Air / Water / Waste match the 2D project; Soil is the new earthy brown.
public static class PollutionPalette
{
    public static Color ColorOf(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Air:   return new Color(0.788f, 0.706f, 0.345f);
            case PollutionType.Water: return new Color(0.290f, 0.639f, 0.780f);
            case PollutionType.Waste: return new Color(0.780f, 0.353f, 0.627f);
            default:                  return new Color(0.545f, 0.396f, 0.239f);
        }
    }
}
