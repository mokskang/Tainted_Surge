using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// An item for the player to choose: the game stands still on three cards - three different items, each with its
/// picture, its name, what it does and what it costs - until one is clicked. Once on each
/// showing, R deals three others instead.
/// It waits its turn: never over a level-up's skill cards, the pause screen, a title card or another of these.
/// While the cards are up, the pause screen can be opened over them to look at the stats (PauseMenu.Peek).
/// (The item is given here, when its card is chosen - not by whoever asks for the cards.)
public class ItemRewardCard : MonoBehaviour
{
    private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
    private const int Choices = 3;
    private const float CardWidth = 232f, CardHeight = 300f, CardGap = 14f;
    private const float GroundCorner = 12f;   // how round the moving ground's corners are (to sit inside the card's)

    private static bool showing;
    private bool mine;

    /// The item cards are up (the game stands still on them).
    public static bool Showing { get { return showing; } }

    /// 'item' is not used any more (the player chooses among three): kept so that whoever asks need not change.
    public static void Show(ItemSystem.Item item, string reason)
    {
        if (EndingSequence.Active || ItemSystem.Instance == null) return;   // (nobody is playing during the ending)
        var go = new GameObject("ItemRewardCard");
        var card = go.AddComponent<ItemRewardCard>();
        card.StartCoroutine(card.Run(reason));
    }

    private void OnDestroy()
    {
        // (the level left while the cards were up: the game must not stay frozen)
        if (!mine) return;
        showing = false;
        if (Time.timeScale == 0f) Time.timeScale = 1f;
    }

    private class Card
    {
        public RectTransform root;
        public Image edge;
        public RectTransform icon;
        public ItemSystem.Item item;
        public Image light;
        public TMP_Text name;
        public Material ground;   // the moving ground of a top or developer's card (null on the others)
        public TMP_Text lines;
        public List<StatIcons.Mark> marks;
        public bool iconsPlaced;
    }

    private IEnumerator Run(string reason)
    {
        yield return null;
        // Its turn: nothing else is holding the game still.
        while (showing || Time.timeScale == 0f || StageTitleCard.Showing || WeaponIntroCard.Waiting) yield return null;
        showing = true;
        mine = true;
        Time.timeScale = 0f;
        AudioManager.Play("ItemPickup");

        var items = ItemSystem.Instance;
        ItemSystem.Item chosen = null;
        int swapsLeft = items != null ? items.itemSwaps : 0;   // (each showing has its own)

        Canvas canvas = HudBuilder.CreateCanvas(transform, "ItemCards", 70);
        var group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image dim = HudBuilder.CreateImage("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.62f));
        HudBuilder.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);

        TMP_Text heading = HudBuilder.CreateText("Heading", canvas.transform, 13f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.7f));
        HudBuilder.Pin(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, CardHeight * 0.5f + 34f), new Vector2(600f, 20f));
        heading.characterSpacing = 6f;
        heading.text = (string.IsNullOrEmpty(reason) ? Loc.T("ITEM") : Loc.T(reason).ToUpper()) + "  -  " + Loc.T("CHOOSE ONE");

        TMP_Text hint = HudBuilder.CreateText("Hint", canvas.transform, 10f, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.4f));
        HudBuilder.Pin(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -CardHeight * 0.5f - 30f), new Vector2(600f, 16f));
        hint.characterSpacing = 6f;

        var holder = new GameObject("Cards", typeof(RectTransform));
        holder.transform.SetParent(canvas.transform, false);
        HudBuilder.Stretch((RectTransform)holder.transform, 0f, 0f, 0f, 0f);

        var cards = new List<Card>();
        while (items != null && chosen == null)
        {
            // Deal: three different items (fewer only if there are fewer).
            foreach (Card old in cards) { if (old.ground != null) Destroy(old.ground); Destroy(old.root.gameObject); }
            cards.Clear();
            ItemSystem.Item[] dealt = items.Deal(Choices);
            if (dealt.Length == 0) break;
            float span = dealt.Length * CardWidth + (dealt.Length - 1) * CardGap;
            for (int i = 0; i < dealt.Length; i++)
                cards.Add(Build(holder.transform, dealt[i], items, -span * 0.5f + CardWidth * 0.5f + i * (CardWidth + CardGap)));
            // (this card's own swaps first, then the ones kept from Playing Cards)
            bool canSwap = swapsLeft > 0 || items.extraSwaps > 0;
            hint.text = Loc.T("CLICK A CARD")
                      + (canSwap ? "     " + Loc.T("R TO SWAP ALL") + " (" + (swapsLeft + items.extraSwaps) + " " + Loc.T("LEFT") + ")" : "");

            // In, then wait for a choice (or a swap).
            float up = 0f;
            bool swap = false;
            while (chosen == null && !swap)
            {
                // (the stats are open over the cards: no click or key is theirs until that screen is closed)
                if (PauseMenu.Peeking) { yield return null; continue; }
                Time.timeScale = 0f;   // (held still under it, whatever else lets the game run on meanwhile)
                up += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(up / 0.3f);
                group.alpha = Mathf.Max(group.alpha, k);
                hint.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);

                int over = Animate(cards, k, true);

                if (up > 0.45f)
                {
                    int pick = -1;
                    if (Input.GetMouseButtonDown(0) && over >= 0) pick = over;   // (by a click only: no key picks a card)
                    if (pick >= 0) { chosen = cards[pick].item; AudioManager.Click(); }
                    else if (canSwap && Input.GetKeyDown(KeyCode.R))
                    {
                        swap = true;
                        if (swapsLeft > 0) swapsLeft--; else items.extraSwaps--;
                        AudioManager.Play("ItemPickup");
                    }
                }
                yield return null;
            }
        }

        // Jonathan's Pocket: what is in it comes out here, on cards of its own - three items at once, then as many
        // reaches more as the player dares (each may find an item, or Useless Scrap).
        bool given = false;
        if (items != null && chosen != null && chosen.name == "Jonathan's Pocket")
        {
            items.Grant(chosen);
            given = true;
            ItemSystem.Item[] found = items.TakeFromPocket();
            int reaches = Mathf.Max(0, items.pocketReaches);
            string said = Loc.T("JONATHAN'S POCKET  -  YOU FOUND");
            bool closed = false;
            while (!closed)
            {
                foreach (Card old in cards) { if (old.ground != null) Destroy(old.ground); Destroy(old.root.gameObject); }
                cards.Clear();
                float span = found.Length * CardWidth + (found.Length - 1) * CardGap;
                for (int i = 0; i < found.Length; i++)
                    cards.Add(Build(holder.transform, found[i], items, -span * 0.5f + CardWidth * 0.5f + i * (CardWidth + CardGap)));
                heading.text = said;
                hint.text = reaches > 0 ? Loc.T("E TO REACH IN AGAIN") + " (" + reaches + " " + Loc.T("LEFT") + ")     " + Loc.T("SPACE TO CLOSE THE POCKET") : Loc.T("SPACE TO GO ON");

                float up = 0f;
                bool again = false;
                while (!closed && !again)
                {
                    if (PauseMenu.Peeking) { yield return null; continue; }
                    Time.timeScale = 0f;
                    up += Time.unscaledDeltaTime;
                    hint.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
                    Animate(cards, Mathf.Clamp01(up / 0.3f), false);
                    if (up > 0.45f)
                    {
                        if (reaches > 0 && Input.GetKeyDown(KeyCode.E)) again = true;
                        else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) closed = true;
                    }
                    yield return null;
                }
                if (!again) break;

                reaches--;
                ItemSystem.Item got = items.ReachIntoPocket();
                AudioManager.Play("ItemPickup");
                found = got != null ? new[] { got } : new ItemSystem.Item[0];
                said = got == null ? Loc.T("THE POCKET IS EMPTY")
                     : got.name == "Useless Scrap" ? Loc.T("USELESS SCRAP") + "  -  " + Loc.T(items.LastScrap ?? "").ToUpper()
                     : Loc.T("YOU FOUND") + "  -  " + Loc.T(got.name).ToUpper();
            }
        }

        // Out.
        float out_ = 0f;
        while (out_ < 0.2f)
        {
            out_ += Time.unscaledDeltaTime;
            group.alpha = 1f - Mathf.Clamp01(out_ / 0.2f);
            yield return null;
        }
        foreach (Card old in cards) if (old.ground != null) Destroy(old.ground);
        if (items != null && chosen != null && !given) items.Grant(chosen);

        mine = false;
        showing = false;
        Time.timeScale = 1f;
        Destroy(gameObject);
    }

    /// The cards' life for one frame: they grow in ('k' 0-1), the one under the pointer a little larger ('pointer':
    /// does the pointer matter here), each in its tier's colour. Returns the card under the pointer (-1: none).
    private static int Animate(List<Card> cards, float k, bool pointer)
    {
        int over = -1;
        for (int i = 0; i < cards.Count; i++)
        {
            bool on = pointer && RectTransformUtility.RectangleContainsScreenPoint(cards[i].root, Input.mousePosition, null);
            if (on) over = i;
            float size = Mathf.Lerp(0.86f, 1f, 1f - (1f - k) * (1f - k)) * (on ? 1.05f : 1f);
            cards[i].root.localScale = Vector3.Lerp(cards[i].root.localScale, Vector3.one * size, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            // (the icons before its lines: put there once the card is on the screen and its text laid out)
            if (!cards[i].iconsPlaced) { cards[i].iconsPlaced = true; StatIcons.Place(cards[i].lines, cards[i].marks); }
            // In its tier's colour (the developer's turns through every colour); the ground moves by this clock,
            // the game's own standing still.
            Color tint = ItemSystem.ColourOf(cards[i].item.tier, Time.unscaledTime + i * 0.6f);
            cards[i].edge.color = new Color(tint.r, tint.g, tint.b, on ? 1f : 0.6f);
            if (cards[i].item.tier == ItemSystem.Tier.Developer)
            {
                cards[i].name.color = tint;
                cards[i].light.color = new Color(tint.r, tint.g, tint.b, 0.4f);
            }
            if (cards[i].ground != null) cards[i].ground.SetFloat("_Clock", Time.unscaledTime);
            if (cards[i].icon != null) cards[i].icon.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.unscaledTime * 2.2f + i));
        }
        return over;
    }

    private static TMP_Text Words(Transform card, string name, string words, float size, Color colour, float top, float height)
    {
        TMP_Text t = HudBuilder.CreateText(name, card, size, TextAlignmentOptions.Top, colour);
        HudBuilder.Pin(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, top), new Vector2(CardWidth - 28f, height));
        t.enableWordWrapping = true;
        t.overflowMode = TextOverflowModes.Truncate;
        t.text = words;
        return t;
    }

    private static Card Build(Transform parent, ItemSystem.Item item, ItemSystem items, float x)
    {
        var made = new Card { item = item };
        Image card = HudBuilder.CreateImage("Card", parent, new Color(0.04f, 0.06f, 0.07f, 0.96f));
        card.sprite = FlatCardArt.Panel;
        card.type = Image.Type.Sliced;
        made.root = card.rectTransform;
        HudBuilder.Pin(made.root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(CardWidth, CardHeight));
        made.root.localScale = Vector3.one * 0.86f;

        Color tint = ItemSystem.ColourOf(item.tier);

        // A top item's card glows in its colour; the developer's is every colour at once (Resources/ItemTier).
        if (item.tier == ItemSystem.Tier.Top || item.tier == ItemSystem.Tier.Developer)
        {
            Material moving = Resources.Load<Material>("ItemTier");
            if (moving != null)
            {
                Image ground = HudBuilder.CreateImage("Ground", card.transform, Color.white);
                HudBuilder.Stretch(ground.rectTransform, 0f, 0f, 0f, 0f);   // (no sprite: the shader cuts the corners)
                made.ground = new Material(moving);
                made.ground.SetColor("_Color", tint);
                made.ground.SetFloat("_Rainbow", item.tier == ItemSystem.Tier.Developer ? 1f : 0f);
                made.ground.SetVector("_Size", new Vector4(CardWidth, CardHeight, 0f, 0f));
                made.ground.SetFloat("_Radius", GroundCorner);
                made.ground.SetFloat("_Clock", Time.unscaledTime);
                ground.material = made.ground;
            }
        }

        made.edge = HudBuilder.CreateImage("Edge", card.transform, new Color(tint.r, tint.g, tint.b, 0.6f));
        made.edge.sprite = FlatCardArt.Outline;
        made.edge.type = Image.Type.Sliced;
        HudBuilder.Stretch(made.edge.rectTransform, 0f, 0f, 0f, 0f);

        // Its picture, with a soft light behind it.
        Image light = HudBuilder.CreateImage("Light", card.transform, new Color(tint.r, tint.g, tint.b, item.tier == ItemSystem.Tier.Common ? 0.18f : 0.32f));
        made.light = light;
        light.sprite = FlatCardArt.Glow;
        HudBuilder.Pin(light.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(160f, 160f));
        Sprite picture = items.PictureOf(item.name);
        if (picture != null)
        {
            Image image = HudBuilder.CreateImage("Icon", card.transform, Color.white);
            image.sprite = picture;
            image.preserveAspect = true;
            made.icon = image.rectTransform;
            HudBuilder.Pin(made.icon, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(92f, 92f));
        }

        int have = items.Count(item);
        TMP_Text name = Words(card.transform, "Name", Loc.T(item.name).ToUpper(), 16f, item.tier == ItemSystem.Tier.Common ? Color.white : tint, -138f, 40f);
        made.name = name;
        name.fontStyle = FontStyles.Bold;
        name.enableAutoSizing = true;
        name.fontSizeMin = 10f;
        name.fontSizeMax = 16f;
        Words(card.transform, "Have", ItemSystem.NameOf(item.tier) + "   -   " + (have > 0 ? Loc.T("YOU HAVE") + " " + have : Loc.T("NEW")), 9f,
              item.tier == ItemSystem.Tier.Common ? new Color(1f, 1f, 1f, 0.55f) : Color.Lerp(tint, Color.white, 0.35f), -178f, 14f).characterSpacing = 4f;
        // What it does, a line each, with the icon of the stat a line speaks of before it.
        var marks = new List<StatIcons.Mark>();
        TMP_Text lines = Words(card.transform, "Line", StatIcons.Lines(item.gains, item.losses, marks), 11.5f, Color.white, -196f, 66f);
        if (item.gains.Length == 0 && item.losses.Length == 0) lines.text = item.Lines;
        made.lines = lines;
        made.marks = marks;
        string cost = item.HasCost ? item.pollutionText : "";
        TMP_Text note = Words(card.transform, "Cost", cost, 11f, new Color(0.85f, 0.85f, 0.8f), -264f, 28f);
        note.fontStyle = FontStyles.Italic;
        return made;
    }
}
