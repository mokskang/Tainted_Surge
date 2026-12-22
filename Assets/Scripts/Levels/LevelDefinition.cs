/// One level: a name, the missions that have to be completed in order, and
/// the scene to go on to afterwards (empty when there is no next level yet).
public class LevelDefinition
{
    public readonly string name;
    public readonly string nextSceneName;
    public readonly LevelObjective[] objectives;

    public LevelDefinition(string name, string nextSceneName, params LevelObjective[] objectives)
    {
        this.name = name;
        this.nextSceneName = nextSceneName ?? "";
        this.objectives = objectives;
    }

    public bool HasNextScene
    {
        get { return nextSceneName.Length > 0; }
    }
}
