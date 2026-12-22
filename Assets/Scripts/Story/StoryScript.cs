using System.Collections.Generic;

/// Every line of the story, in one place - edit the text here.
///
/// A line is "SPEAKER: what they say"; without a speaker it is narration.
/// The lines of a level are looked up by the scene's name.
public static class StoryScript
{
    public const string Guide = "DUDU";
    public const string Hand = "JIM";

    /// Black screen before Level 1 (once each time the game is started).
    public static readonly string[] Opening =
    {
        "The human world was severely polluted.",
        "The humans are gone. The pollution they left behind never faded.",
        "From it, spirits were born - most of them twisted, a few of them kind.",
    };

    /// Black screen after JIM falls.
    public static readonly string[] Ending =
    {
        "JIM releases the last of his power. Purifying energy washes over the whole world.",
        "The air clears. The water runs. The soil breathes.",
        "Thank \"you\" for what you did for this world.",
        "The world is slowly becoming clean again.",
    };

    /// The levels the ending flies over, in order (scene names). One line of
    /// 'Ending' above is shown over each.
    public static readonly string[] EndingScenes = { "Stage1-City", "Stage2-Sewer", "Stage3-Forest", "Stage4-Source" };

    /// Shown at the very end.
    public const string EndingTitle = "TAINTED SURGE\n\n<size=60%>Thank you for playing</size>";

    /// The credits that roll up the right of the screen during the ending. An empty line leaves a gap.
    public static readonly string[] Credits =
    {
        "<b>TAINTED SURGE</b>",
        "",
        "",
        "<size=80%>GAME DESIGN</size>",
        "<size=80%>GAME DEVELOPMENT</size>",
        "<size=80%>GAME MUSIC</size>",
        "<size=80%>VISUAL EFFECTS</size>",
        "Mok Shao Kang",
        "",
        "",
        "<b>SPECIAL THANKS</b>",
        "",
        "<size=80%>SUPERVISOR</size>",
        "Ms. Safinaz Binti Mustapha",
        "",
        "<size=80%>MODERATOR</size>",
        "Dr. Tan Bee Sian",
        "",
        "",
        "A Final Year Project",
    };

    public class Level
    {
        /// The guide floats beside the player in this level.
        public bool guide = true;
        /// Said a moment after the level starts.
        public string[] intro;
        /// Said when something happens; see StoryDirector for the keys.
        public Dictionary<string, string[]> events = new Dictionary<string, string[]>();
    }

    private static readonly Dictionary<string, Level> Levels = new Dictionary<string, Level>
    {
        { "Stage1-City", new Level {
            intro = new[]
            {
                "DUDU: You're awake. Good. I'm DUDU - I'll guide you.",
                "DUDU: This city is drowning in pollution. Hold out until the way down opens.",
                "DUDU: Careful what power you take. The fast kind feeds the meters.",
            },
            events =
            {
                { "boss", new[] { "DUDU: A meter is full - the pollution has taken a body. Bring it down!" } },
                { "exit", new[] { "DUDU: The manhole is open. Run for it!" } },
                { "won",  new[] { "DUDU: Well done. What you cleansed, I will keep safe." } },
            } } },

        { "Stage2-Sewer", new Level {
            intro = new[]
            {
                "DUDU: The sewers. Four altars once kept this water clean.",
                "DUDU: Activate them all. Stand close and hold on - they take time.",
            },
            events =
            {
                { "altar_first", new[] { "DUDU: It works. I can feel its power... let me hold on to it." } },
                { "altar_last",  new[] { "DUDU: All four. So much power in one place." } },
                { "won",         new[] { "DUDU: Don't worry about where it goes. Trust me." } },
            } } },

        { "Stage3-Forest", new Level {
            intro = new[]
            {
                "DUDU: The forest is sick. The sources of it are scattered across the river.",
                "DUDU: Destroy every source. What is purified will be of great use.",
                "DUDU: When the last source is gone, the altar at the heart of the forest will wake. Activate it.",
            },
            events =
            {
                { "source_first", new[] { "DUDU: Purified. I will keep it for you - it would only fade here." } },
                { "source_last",  new[] { "DUDU: That was the last one. I can sense so much purified energy." } },
                { "won",          new[] { "DUDU: One place left. The place it all came from." } },
            } } },

        { "Stage4-Source", new Level {
            intro = new[]
            {
                "DUDU: This is where the pollution was born.",
                "DUDU: Survive twenty waves. If any meter fills here, a horde comes for you.",
                "DUDU: When it falls quiet, there is an altar in the cave to the north.",
            },
            events =
            {
                { "wave_half",  new[] { "DUDU: Halfway. The source is sending its strongest now." } },
                { "altar_open", new[] { "DUDU: It is quiet. Let's hurry to the cave and activate the altar!" } },
                { "ambush",     new[] { "DUDU: They are guarding it. Activate it - it will only take a moment!" } },
                // The turn: said over the repaired altar, just before the hand appears.
                { "betrayal", new[]
                    {
                        "DUDU: Finally. The last one.",
                        "DUDU: Did you never wonder why I had you activate these altars?",
                        "DUDU: It is all because of you pollutants that our human world became like this...",
                        "DUDU: But you really are easy to fool... carrying out my plan without a second thought.",
                        "DUDU: Now, all the energy you purified is mine.",
                    } },
                { "hand", new[] { "JIM: Once I destroy you, I will remake this world." } },
                // In the void, where the hand is fought.
                { "void", new[]
                    {
                        "JIM: I will remake this world with my own hand. You are only a tool I used.",
                    } },
                { "hand_half", new[] { "JIM: I am the one who brought you into being. You cannot destroy me!" } },
                { "hand_dead", new[]
                    {
                        "JIM: ......",
                        "JIM: So this is what it feels like to be purified.",
                        "JIM: I only wanted to purify everything, and bring the world back to how it was.",
                        "JIM: I am sorry. You were born from the pollution we humans made.",
                        "JIM: ......",
                        "JIM: There is a little power left in me...",
                        "JIM: Let me do one last thing for this world.",
                    } },
            } } },
    };

    /// The lines of the level in scene 'sceneName', or null when it has none.
    public static Level For(string sceneName)
    {
        Level level;
        return Levels.TryGetValue(sceneName, out level) ? level : null;
    }
}
