using System.Collections.Generic;
using UnityEngine;

/// Defines the level a scene is. Put one on an empty GameObject in the scene
/// and tune it in the Inspector - there is nothing to edit in code:
///
///  - the level's name and how long the player has to survive,
///  - which scene comes next (Build Settings must contain it),
///  - this level's pollution numbers (start values, how fast they rise,
///    when a boss appears and how far defeating it brings the meter down).
///
/// A scene with altars (Altar) is won by repairing them all instead of by
/// surviving. If the scene also has a LevelExit (the manhole in Level 1) the level gets
/// a second mission, "Reach the manhole", which unlocks when the survive time
/// is up. A scene without a LevelSettings still works: it plays as a plain
/// 5-minute survival with the default pollution numbers.
public class LevelSettings : MonoBehaviour
{
    [Header("Level")]
    public string levelName = "Level 1";

    [Tooltip("Seconds to survive. When they are up the exit opens (if the scene has one), otherwise the level is won. Not used in a level with altars: there the mission is to repair them all.")]
    public float surviveSeconds = 300f;

    [Tooltip("Scene to load after this level is won (it must be added to Build Settings). Leave empty while there is no next level.")]
    public string nextSceneName = "";

    [Header("More enemies as the mission goes on")]
    [Tooltip("Seconds an altar of this level takes to activate. 0 = each altar's own Repair Seconds.")]
    public float altarRepairSeconds = 0f;
    [Tooltip("Each altar activated: the spawner sends this many more enemies at a time.")]
    public int moreEnemiesPerAltar = 0;
    [Tooltip("Each pollution source destroyed: the spawner sends this many more enemies at a time.")]
    public int moreEnemiesPerSource = 0;

    /// The spawner sends 'more' more enemies each time it sends any, from now on.
    public static void SendMore(int more)
    {
        if (more == 0) return;
        var spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.spawnsAtOnce = Mathf.Max(1, spawner.spawnsAtOnce + more);
    }

    [Header("Waves (the final level; 0 = not a wave level)")]
    [Tooltip("Survive this many waves. The altar in the scene stays sealed until they are over, then has to be repaired.")]
    public int waves = 0;
    [Tooltip("Seconds one wave lasts.")]
    public float waveSeconds = 20f;
    [Tooltip("A random pollution boss (no fence, never the same kind twice until all four have come) at every this-many-th wave.")]
    public int bossEveryWaves = 5;
    [Tooltip("After this wave elites come even with every meter below High.")]
    public int elitesAfterWave = 10;
    [Tooltip("Enemies that appear round the altar at once when the player comes to repair it.")]
    public int ambushCount = 40;
    [Tooltip("The ambush springs when the player is this close to the altar - or steps inside the altar's own range (its Interact Radius), whichever is further out.")]
    public float ambushTriggerDistance = 14f;
    [Tooltip("No longer used: the ambush comes from where the level's enemies come from (the spawner's Spawn Distance).")]
    public Vector2 ambushRing = new Vector2(6f, 13f);

    [Header("The way out (a level to survive)")]
    [Tooltip("When the survive time is up, the way out appears on open ground Exit Distance from the player and has to be reached. (A scene with a LevelExit of its own keeps that one.)")]
    public bool exitAppears;
    [Tooltip("What appears (the manhole). Empty: a plain glowing marker.")]
    public GameObject exitPrefab;
    public string exitLabel = "manhole";
    [Tooltip("How far from the player it appears, in metres.")]
    public float exitDistance = 20f;
    [Tooltip("Seconds the player has to stand on it to go down.")]
    public float exitEnterSeconds = 3f;
    [Tooltip("Coming this close to it springs an ambush of this many enemies, from where the level's enemies come from.")]
    public float exitAmbushDistance = 5f;
    public int exitAmbushCount = 30;

    [Tooltip("TESTING (Editor and development builds only): skip the waves, the altar and the cutscene and start straight in the void against the hand. Tick skills in SkillUpgradeUI's Skill test box to arrive with them.")]
    public bool testStartInVoid;
    [Tooltip("TESTING (Editor and development builds only): a level to survive starts with its time all but up (2 seconds left) - straight to the way out appearing. Tick skills in SkillUpgradeUI's Skill test box to have something to fight the ambush with.")]
    public bool testSurviveAlmostOver;
    [Tooltip("TESTING (Editor and development builds only): the waves count as survived and the player starts inside the cave, a few steps from the unsealed altar - walk up, repair it and the ending plays.")]
    public bool testStartAtAltar;
    [Tooltip("TESTING (Editor and development builds only): start in the void and the hand falls at once - straight to the scene that plays when JIM is beaten (his last words, the burst, the ending).")]
    public bool testJimDefeated;
    [Tooltip("TESTING (Editor and development builds only): play the game's ending (the flight over every level, credits) as soon as this level starts. Works in any level.")]
    public bool testPlayEnding;
    [Tooltip("With Test Play Ending: the ending flies over this level only, not all four (to look at this level's part without waiting).")]
    public bool testEndingThisLevelOnly;

    [Header("Ending")]
    [Tooltip("The ending plays the FIRST version of its music (Reborn Light, a fifth quieter) with that version's timing - the title's time ends with the music - instead of the second (Reborn Light 2, title at 1:50). Set it on the level the ending starts from (Stage 4), or on any level together with Test Play Ending.")]
    public bool endingFirstMusic;
    [Tooltip("The clean ground of this level: in the ending this material spreads out under the wave of energy, over the object called Ground. Empty: the ground stays as it is.")]
    public Material purifiedGround;
    [Tooltip("In the ending, this many extra plants sprout on open ground as the wave passes (copies of the objects under PurifyTemplates; 0 = none). Only in a level that has PurifyTemplates.")]
    public int extraPlants = 45;
    [Tooltip("How big the extra plants are, x the template's size (smallest, biggest). Most come out small, a few big.")]
    public Vector2 extraPlantSize = new Vector2(0.3f, 1.25f);
    [Tooltip("How much room each extra plant keeps round itself, x the usual (1 = bushes on open ground; lower lets small plants stand between trees).")]
    public float extraPlantSpacing = 1f;

    [Header("The ending's flight over this level")]
    [Tooltip("Off: the flight starts where the player starts the level, and heads for the middle of the map. On: it starts at Ending Flight Start instead (the player's own start is left alone).")]
    public bool endingFlightStartSet;
    [Tooltip("Where the flight starts, on the map: X and Z in the world.")]
    public Vector2 endingFlightStart;

    [Header("Pollution of this level")]
    public PollutionProfile pollution = new PollutionProfile();

    /// The level this scene defines - or the default Level 1 when the scene
    /// has no LevelSettings. 'exit' is the scene's LevelExit (null if none):
    /// with one, "Reach the <exit>" follows the survive mission.
    public static LevelDefinition BuildDefinition(LevelSettings settings, LevelExit exit)
    {
        string name = settings != null ? settings.levelName : "Level 1";
        float seconds = settings != null ? settings.surviveSeconds : 300f;
        string next = settings != null ? settings.nextSceneName : "";

        // A level with altars (Level 2) is won by repairing them all; any
        // other by surviving.
        var objectives = new List<LevelObjective>();
        if (settings != null && settings.waves > 0)
        {
            // The final level: the waves first, then the sealed altar.
            WaveDirector director = WaveDirector.Create(settings);
            objectives.Add(new SurviveWavesObjective(director));
            if (Altar.AnyToActivate()) objectives.Add(new RepairSealedAltarObjective(director));
            // ... and the hand waiting (switched off) in the void beyond it.
            if (FindObjectOfType<HandBoss>(true) != null) objectives.Add(new DefeatHandObjective());
        }
        else if (FindObjectOfType<HandBoss>() != null) objectives.Add(new DefeatHandObjective());   // a scene with only the hand
        else if (Altar.AnyToActivate())
        {
            // With pollution sources too (the forest): the sources first, the altars sealed until they are all purified.
            if (FindObjectsOfType<PollutionSource>().Length > 0)
            {
                foreach (Altar altar in FindObjectsOfType<Altar>()) altar.locked = true;
                objectives.Add(new PurifySourcesObjective());
            }
            objectives.Add(new RepairAltarsObjective());
        }
        else if (FindObjectsOfType<PollutionSource>().Length > 0) objectives.Add(new PurifySourcesObjective());   // Level 3
        else objectives.Add(new SurviveObjective(seconds));
        if (exit != null) objectives.Add(new ReachExitObjective(exit.label));

        return new LevelDefinition(name, next, objectives.ToArray());
    }

    /// The scene's pollution numbers - the defaults when it has no LevelSettings.
    public static PollutionProfile FindProfile()
    {
        LevelSettings settings = FindObjectOfType<LevelSettings>();
        if (settings != null && settings.pollution != null) return settings.pollution;
        return new PollutionProfile();
    }
}
