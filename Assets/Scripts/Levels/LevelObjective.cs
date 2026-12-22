using UnityEngine;

/// How the current run is going, handed to the level's objectives every frame.
public struct LevelStats
{
    /// Seconds survived - the same clock as the on-screen timer (it stops
    /// while the Codex is open, and doesn't run while the level-up panel
    /// has the game frozen).
    public float time;
    public int kills;
    public int bossesDefeated;
    public int playerLevel;
    /// Mean pollution (0-100) over the run so far.
    public float averagePollution;

    // The level's exit (the manhole in Level 1), if the scene has one.
    public bool exitOpen;
    public bool exitReached;
    /// Ground distance from the player to the exit; -1 when there is no exit.
    public float exitDistance;
    /// How far away the exit was at the moment it opened.
    public float exitStartDistance;
}

/// What a level asks of the player. Each kind of goal is a subclass; a
/// level holds a list of them (the "Stage Request Missions" in the report's
/// HUD) and works through them in order, so a different level is just a
/// different list. The tracker, the win check and the result screen all go
/// through this class and don't need to change.
public abstract class LevelObjective
{
    /// Short goal text, e.g. "Survive 5:00".
    public abstract string Describe();

    /// 0-1 progress toward completing the goal (drives the tracker bar).
    public abstract float Progress(LevelStats stats);

    /// Short progress text shown beside the bar, e.g. "2:35 left".
    public abstract string ProgressText(LevelStats stats);

    public virtual bool IsComplete(LevelStats stats)
    {
        return Progress(stats) >= 1f;
    }

    /// Kept out of sight for now (the tracker shows no row for it and the level's opening doesn't list it):
    /// a mission the player isn't to know about until it comes.
    public virtual bool Hidden { get { return false; } }

    /// Called once, when the objective before this one is completed. Lets an
    /// objective start something - the exit objective opens the manhole here.
    public virtual void OnActivated(LevelManager level)
    {
    }

    /// 300 seconds -> "5:00". Rounds up, so a countdown never shows 0:00
    /// before the goal is actually met.
    public static string FormatMinutes(float seconds)
    {
        int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return (total / 60) + ":" + (total % 60).ToString("00");
    }
}

/// "Stay alive for N seconds."
public class SurviveObjective : LevelObjective
{
    private readonly float seconds;

    /// How long there is to survive.
    public float Seconds { get { return seconds; } }

    public SurviveObjective(float seconds)
    {
        this.seconds = seconds;
    }

    public override string Describe()
    {
        return "Survive " + FormatMinutes(seconds);
    }

    public override float Progress(LevelStats stats)
    {
        return seconds > 0f ? Mathf.Clamp01(stats.time / seconds) : 1f;
    }

    public override string ProgressText(LevelStats stats)
    {
        return FormatMinutes(seconds - stats.time) + " left";
    }
}

/// "Repair the altars." Done once every altar in the scene (Altar) is
/// repaired; the tracker counts them, e.g. "2/4".
public class RepairAltarsObjective : LevelObjective
{
    public override string Describe()
    {
        return Altar.All.Count == 1 ? "Activate the altar" : "Activate the altars";
    }

    /// The mission before this one is done (the forest: every source is
    /// purified): altars that were kept sealed until now open.
    public override void OnActivated(LevelManager level)
    {
        bool opened = false;
        foreach (Altar altar in Altar.All)
            if (altar != null && altar.locked) { altar.locked = false; opened = true; }
        var pollution = PollutionManager.Instance;
        if (opened && pollution != null) pollution.Announce("THE ALTAR AWAKENS - ACTIVATE IT", new Color(0.55f, 1f, 0.75f));
    }

    public override float Progress(LevelStats stats)
    {
        int total = Altar.All.Count;
        return total > 0 ? (float)Altar.RepairedCount / total : 0f;
    }

    public override string ProgressText(LevelStats stats)
    {
        return Altar.RepairedCount + "/" + Altar.All.Count;
    }

    public override bool IsComplete(LevelStats stats)
    {
        return Altar.All.Count > 0 && Altar.RepairedCount >= Altar.All.Count;
    }
}

/// "Survive N waves" (the final level). The waves, their bosses and the
/// count all live in WaveDirector; this only reports them.
public class SurviveWavesObjective : LevelObjective
{
    private readonly WaveDirector director;

    public SurviveWavesObjective(WaveDirector director)
    {
        this.director = director;
    }

    public override string Describe()
    {
        return "Survive " + director.totalWaves + " waves";
    }

    public override float Progress(LevelStats stats)
    {
        return director.WaveProgress;
    }

    public override string ProgressText(LevelStats stats)
    {
        if (director.LastWaveOver) return "Defeat the boss";
        return "Wave " + director.Wave + "/" + director.totalWaves;
    }

    public override bool IsComplete(LevelStats stats)
    {
        return director.WavesCleared;
    }
}

/// "Repair the altar" after the waves (the final level): the altar is
/// sealed until this mission starts, an ambush springs as the player comes
/// near, and the repair drives every enemy off (see WaveDirector).
public class RepairSealedAltarObjective : LevelObjective
{
    private readonly WaveDirector director;

    public RepairSealedAltarObjective(WaveDirector director)
    {
        this.director = director;
    }

    public override string Describe()
    {
        return "Activate the altar in the cave";
    }

    public override float Progress(LevelStats stats)
    {
        float best = 0f;
        foreach (var a in Altar.All) best = Mathf.Max(best, a.Progress);
        return best;
    }

    public override string ProgressText(LevelStats stats)
    {
        if (!director.AltarOpen) return "Sealed";
        return Altar.RepairedCount > 0 ? "Done" : "Go to the cave";
    }

    public override bool IsComplete(LevelStats stats)
    {
        return director.EndingDone;
    }

    public override void OnActivated(LevelManager level)
    {
        director.OpenAltar();
    }
}

/// "Defeat JIM" (the end of Level 4): the giant hand. The tracker bar fills as its
/// health goes down.
public class DefeatHandObjective : LevelObjective
{
    public override string Describe()
    {
        return "Defeat " + HandBoss.BossName;
    }

    /// Not shown until the hand is there to be fought (in the void).
    public override bool Hidden { get { return HandBoss.Instance == null && !HandBoss.Defeated; } }

    public override float Progress(LevelStats stats)
    {
        if (HandBoss.Defeated) return 1f;
        return HandBoss.Instance != null ? Mathf.Min(0.99f, 1f - HandBoss.Instance.HpRatio) : 0f;
    }

    public override string ProgressText(LevelStats stats)
    {
        if (HandBoss.Defeated) return "Done";
        return HandBoss.Instance != null ? Mathf.CeilToInt(HandBoss.Instance.HpRatio * 100f) + "% HP" : "";
    }

    public override bool IsComplete(LevelStats stats)
    {
        // Won once the ending has played (it goes to the main menu itself
        // when the game has one).
        return HandBoss.Defeated && (StoryDirector.Instance == null || StoryDirector.Instance.EndingDone);
    }
}

/// "Purify the sources." Done once every pollution source in the scene
/// (PollutionSource) is destroyed; the tracker counts them, e.g. "2/5".
public class PurifySourcesObjective : LevelObjective
{
    public override string Describe()
    {
        return "Purify the sources";
    }

    public override float Progress(LevelStats stats)
    {
        return PollutionSource.Total > 0 ? (float)PollutionSource.Purified / PollutionSource.Total : 0f;
    }

    public override string ProgressText(LevelStats stats)
    {
        return PollutionSource.Purified + "/" + PollutionSource.Total;
    }

    public override bool IsComplete(LevelStats stats)
    {
        return PollutionSource.Total > 0 && PollutionSource.Purified >= PollutionSource.Total;
    }
}

/// "Get to the exit." Stays locked until the objective before it is done;
/// activating it starts the finale (see LevelManager.BeginFinale): enemy
/// waves stop, the boss arena drops, the exit opens, and the player has to run
/// to it.
public class ReachExitObjective : LevelObjective
{
    private readonly string label;

    public ReachExitObjective(string label)
    {
        this.label = string.IsNullOrEmpty(label) ? "exit" : label;
    }

    public string Label { get { return label; } }

    public override string Describe()
    {
        return "Reach the " + label;
    }

    public override float Progress(LevelStats stats)
    {
        if (stats.exitReached) return 1f;
        if (!stats.exitOpen || stats.exitStartDistance <= 0f) return 0f;

        // Fills as the player closes in, but only a real arrival gets to 1.
        return Mathf.Min(0.99f, Mathf.Clamp01(1f - stats.exitDistance / stats.exitStartDistance));
    }

    public override string ProgressText(LevelStats stats)
    {
        if (stats.exitReached) return "Done";
        if (!stats.exitOpen) return "Locked";
        return Mathf.CeilToInt(Mathf.Max(0f, stats.exitDistance)) + " m";
    }

    public override bool IsComplete(LevelStats stats)
    {
        return stats.exitReached;
    }

    public override void OnActivated(LevelManager level)
    {
        level.BeginFinale();
    }
}
