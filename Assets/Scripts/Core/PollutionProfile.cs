using UnityEngine;

/// The pollution numbers of one level. It lives on that level's LevelSettings
/// object, so every level can be tuned in the Inspector without touching
/// code - e.g. a city that starts with high Air and Waste, or a sewer that
/// starts with high Water.
///
/// The defaults follow the report (section 4.3.2): a boss appears when a
/// meter reaches 100, and defeating it takes that meter down by 50.
[System.Serializable]
public class PollutionProfile
{
    [Header("Starting values (0-100)")]
    [Range(0f, 100f)] public float airStart = 25f;
    [Range(0f, 100f)] public float waterStart = 25f;
    [Range(0f, 100f)] public float wasteStart = 25f;
    [Range(0f, 100f)] public float soilStart = 25f;

    [Header("Natural rise per second")]
    public float airDrift = 0.10f;
    public float waterDrift = 0.10f;
    public float wasteDrift = 0.10f;
    public float soilDrift = 0.10f;

    [Header("Thresholds")]
    [Tooltip("From here the HUD warns: the label turns orange and the screen edges start to pulse red (report: 'Severe' starts at 70).")]
    [Range(0f, 100f)] public float warningLevel = 70f;
    [Tooltip("A boss of that pollution type appears when its meter reaches this (report: 100).")]
    [Range(1f, 100f)] public float criticalLevel = 100f;
    [Tooltip("How far the meter falls when its boss is defeated (report: 50).")]
    [Range(0f, 100f)] public float bossPollutionDrop = 50f;
    [Tooltip("Final level: a meter reaching the critical level summons no boss (bosses come by wave there). With Critical Horde at 0 the run is lost on the spot; otherwise a horde comes.")]
    public bool criticalEndsLevel;
    [Tooltip("Final level: a meter reaching the critical level brings this many enemies of its family at once, from where enemies come in, and the meter falls by Horde Pollution Drop. 0 = the run is lost instead.")]
    public int criticalHorde = 30;
    [Range(0f, 100f)] public float hordePollutionDrop = 50f;

    public float StartOf(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Air:   return airStart;
            case PollutionType.Water: return waterStart;
            case PollutionType.Waste: return wasteStart;
            default:                  return soilStart;
        }
    }

    public float DriftOf(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Air:   return airDrift;
            case PollutionType.Water: return waterDrift;
            case PollutionType.Waste: return wasteDrift;
            default:                  return soilDrift;
        }
    }
}
