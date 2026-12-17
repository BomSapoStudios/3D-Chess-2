using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// Sizes the UI for the screen (or window) the app is in.
///
/// Phones: unchanged. The menu fills an 844x390 layout and the in-game controls keep their phone size.
///
/// iPad: controls are sized in points like a native iPad app (a little bigger than on iPhone,
/// <see cref="PadZoom"/>), instead of stretching the phone layout until it fills the screen, which made
/// every button almost twice as big as on the phone. The extra room goes around the layout, which is
/// capped at <see cref="MaxMenuWidth"/> x <see cref="MaxMenuHeight"/> and centred. In a small window
/// (Stage Manager, Split View, the iPadOS 26+ resizable windows) the layout still always fits: it
/// shrinks so the whole phone layout is on screen.
/// </summary>
public static class ScreenFit
{
    /// <summary>How much bigger than iPhone (in points) controls are on iPad</summary>
    public const float PadZoom = 1.3f;

    /// <summary>The menu's design size (the iPhone landscape screen in points)</summary>
    public const float MenuWidth = 844f, MenuHeight = 390f;

    /// <summary>Most room a menu screen gets on a big screen; the rest is background</summary>
    public const float MaxMenuWidth = 1100f, MaxMenuHeight = 640f;

    /// <summary>How far the home screen may be scaled up on iPad to fill the space</summary>
    public const float MaxHomeZoom = 1.3f;

    /// <summary>The home screen's size on an upright iPad: the cube above the title and buttons</summary>
    public const float HomeUprightWidth = 480f, HomeUprightHeight = 700f;

    /// <summary>Smallest in-game (OnGUI) layout, in its units: about a landscape iPhone's safe area</summary>
    public const float MinGameWidth = 780f, MinGameHeight = 380f;

#if UNITY_EDITOR
    /// <summary>Editor screenshots (LayoutShots) pretend to be a device: pixels per point, and iPad or not</summary>
    public static float SimulatedPixelsPerPoint { get; set; }
    public static bool SimulatedPad { get; set; }
#endif

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern float _ScreenPixelsPerPoint();
    [DllImport("__Internal")] private static extern bool _ScreenIsPad();
    private static float ppp = -1f;
    private static int pad = -1;
#endif

    /// <summary>
    /// iPad: upright too (the app is landscape on iPhone). Without it iPadOS 26+ shows the landscape
    /// app letterboxed with black bars when the iPad is held upright.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AllowPortraitOnPad()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (!IsPad) return;
        Screen.autorotateToPortrait = true;
        Screen.autorotateToPortraitUpsideDown = true;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
#endif
    }

    /// <summary>True on an iPad (or when the editor is pretending to be one)</summary>
    public static bool IsPad
    {
        get
        {
#if UNITY_EDITOR
            return SimulatedPad;
#elif UNITY_IOS
            if (pad < 0) pad = _ScreenIsPad() ? 1 : 0;
            return pad == 1;
#else
            return false;
#endif
        }
    }

    /// <summary>Screen pixels per point (2 on iPads, 3 on most iPhones); 0 where unknown</summary>
    public static float PixelsPerPoint
    {
        get
        {
#if UNITY_EDITOR
            return SimulatedPixelsPerPoint;
#elif UNITY_IOS
            if (ppp < 0f) ppp = _ScreenPixelsPerPoint();
            return ppp;
#else
            return 0f;
#endif
        }
    }

    /// <summary>Pixels per layout unit on iPad, or 0 when sizes are left to the phone rules</summary>
    public static float PadPixelsPerUnit => IsPad && PixelsPerPoint > 0f ? PixelsPerPoint * PadZoom : 0f;

    /// <summary>
    /// Pixels per menu unit (the CanvasScaler's scale factor). textScale is Larger Text's zoom.
    /// </summary>
    public static float MenuScale(float width, float height, float textScale = 1f)
    {
        // Phones (and anything else): the whole 844x390 layout on screen, as big as it fits
        float fit = Mathf.Min(width / (MenuWidth / textScale), height / (MenuHeight / textScale));
        float pad = PadPixelsPerUnit * textScale;
        return pad > 0f ? Mathf.Min(fit, pad) : fit;
    }

    /// <summary>
    /// The part of the safe area (in pixels) the menu screens use: on a big screen, a centred area
    /// of at most MaxMenuWidth x MaxMenuHeight units, so a screen's parts stay together.
    /// </summary>
    public static Rect MenuArea(Rect safe, float scale, float textScale = 1f)
    {
        if (!IsPad || scale <= 0f) return safe;
        float maxW = MaxMenuWidth / textScale * scale, maxH = MaxMenuHeight / textScale * scale;
        float w = Mathf.Min(safe.width, maxW), h = Mathf.Min(safe.height, maxH);
        return new Rect(safe.x + (safe.width - w) * 0.5f, safe.y + (safe.height - h) * 0.5f, w, h);
    }

    /// <summary>
    /// Pixels per in-game (OnGUI) unit on iPad, or 0 to use the phone rule. It shrinks in a small window
    /// so the whole in-game layout still fits.
    /// </summary>
    public static float GameScale(Rect safe)
    {
        float pad = PadPixelsPerUnit;
        if (pad <= 0f) return 0f;
        return Mathf.Min(pad, safe.width / MinGameWidth, safe.height / MinGameHeight);
    }

    /// <summary>Changes whenever the window or the safe area changes size</summary>
    public static Vector4 Signature => new Vector4(Screen.width, Screen.height, Screen.safeArea.width, Screen.safeArea.height);
}
