using UnityEngine;

/// A tree of the forest level that withers as the level gets polluted:
/// its healthy look gives way to its dead one once the highest pollution
/// meter passes the tree's own level, and comes back when the meter has
/// fallen 'recoverMargin' below it again. Every tree picks its own level
/// between 'witherFrom' and 'witherFrom + witherSpread', so the forest
/// dies off tree by tree instead of all at once.
///
/// Set up (the PineTree / BroadleafTree prefabs): on the root, with the
/// two models as children - Healthy shown, Dead hidden.
public class ForestTree : MonoBehaviour
{
    public GameObject healthyLook;
    public GameObject deadLook;
    [Tooltip("Dead from the start and for good (e.g. the trees round a pollution source).")]
    public bool alwaysDead;
    [Tooltip("The highest pollution meter at which the first trees wither.")]
    public float witherFrom = 60f;
    [Tooltip("The last trees wither this much higher.")]
    public float witherSpread = 15f;
    [Tooltip("A withered tree recovers once the meter is this far below its level.")]
    public float recoverMargin = 5f;

    public bool Withered { get; private set; }

    private float myLevel;
    private float timer;

    private void Start()
    {
        myLevel = witherFrom + Random.value * Mathf.Max(0f, witherSpread);
        timer = Random.value * 0.5f;   // not every tree on the same frame
        Show(alwaysDead);
    }

    private void Update()
    {
        if (alwaysDead || forced) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 0.5f;

        var pollution = PollutionManager.Instance;
        if (pollution == null) return;
        float worst = pollution.Highest;

        if (!Withered && worst >= myLevel) Show(true);
        else if (Withered && worst < myLevel - recoverMargin) Show(false);
    }

    private bool forced;

    /// Takes the tree out of the pollution's hands and shows it dead or
    /// healthy from now on (the ending: every tree withered, then healed
    /// as the wave passes - the ones marked Always Dead too).
    public void Force(bool dead)
    {
        forced = true;
        Show(dead);
    }

    /// Hands a forced tree back to the pollution (after a picture was taken of the forest withered).
    public void Release()
    {
        if (!forced) return;
        forced = false;
        Show(alwaysDead);
        timer = 0f;
    }

    private void Show(bool dead)
    {
        Withered = dead;
        if (healthyLook != null) healthyLook.SetActive(!dead);
        if (deadLook != null) deadLook.SetActive(dead);
    }
}
