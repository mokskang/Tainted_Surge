using UnityEngine;

/// The pictures the flat panels, bars and cards are made of (see UiSprites): all white, to be tinted; the
/// two panels stretch to any size without their corners being squashed.
public static class FlatCardArt
{
    /// A filled rounded rectangle.
    public static Sprite Panel { get { return UiSprites.Get.panel; } }
    /// Just the line round that rectangle.
    public static Sprite Outline { get { return UiSprites.Get.outline; } }
    /// A filled circle.
    public static Sprite Disc { get { return UiSprites.Get.disc; } }
    /// A soft ball of light: bright in the middle, fading to nothing at its edge.
    public static Sprite Glow { get { return UiSprites.Get.glow; } }
    /// A filled diamond with four equal sides (a square stood on its corner).
    public static Sprite Diamond { get { return UiSprites.Get.diamond; } }
}
