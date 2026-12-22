using UnityEngine;

/// Which character the Player is. Each character has its own body (the
/// model PlayerMove turns to face where it walks), other objects it shows
/// (e.g. Jiji's gun) and its own weapon (Jiji: PlayerShoot, MOMO:
/// PlayerFlamethrower). On Awake the chosen one is shown and its weapon
/// switched on; every other character's body, objects and weapon are
/// hidden and switched off. Skill cards for a weapon that is off are never
/// offered.
public class PlayerCharacter : MonoBehaviour
{
    [System.Serializable]
    public class Character
    {
        public string name;
        [Tooltip("Its body: shown, and turned by PlayerMove to face where it walks.")]
        public Transform model;
        [Tooltip("Other objects only this character shows (e.g. its gun).")]
        public GameObject[] shown;
        [Tooltip("Its own weapon, switched on only for this character.")]
        public Behaviour weapon;
    }

    public Character[] characters;
    [Tooltip("Index in Characters of the one played (0 = the first).")]
    public int current;

    /// Set by a character select screen before the level loads to override
    /// 'current' (-1 = use the Inspector's choice).
    public static int chosen = -1;

    public Character Current => characters != null && current >= 0 && current < characters.Length ? characters[current] : null;

    private void Awake()
    {
        if (chosen >= 0) current = chosen;
        Apply();
    }

    private void Start()
    {
        // The weapon this character was born with is shown on a card the first time it is played.
        WeaponIntroCard.Offer(this);
    }

    /// Shows the current character and hides the rest.
    public void Apply()
    {
        if (characters == null) return;

        // Everyone else off first, so a part two characters share stays on.
        for (int i = 0; i < characters.Length; i++)
            if (i != current) Show(characters[i], false);

        Character c = Current;
        if (c == null) return;
        Show(c, true);

        var move = GetComponent<PlayerMove>();
        if (move != null && c.model != null) move.model = c.model;
    }

    private static void Show(Character c, bool on)
    {
        if (c == null) return;
        if (c.model != null) c.model.gameObject.SetActive(on);
        if (c.shown != null)
            foreach (var go in c.shown)
                if (go != null) go.SetActive(on);
        if (c.weapon != null) c.weapon.enabled = on;
    }
}
