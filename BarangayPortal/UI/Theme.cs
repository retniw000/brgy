using Android.Content.Res;
using Android.Graphics;
using BarangayPortal.Data;

namespace BarangayPortal.UI;

/// <summary>Colors from the Figma file (Inabel scheme, Material 3 roles).</summary>
public static class Palette
{
    public static readonly Color Primary = Color.ParseColor("#1F4FE0");
    public static readonly Color OnPrimary = Color.ParseColor("#FFFFFF");
    public static readonly Color PrimaryContainer = Color.ParseColor("#DCE4FF");
    public static readonly Color OnPrimaryContainer = Color.ParseColor("#001A63");

    public static readonly Color Secondary = Color.ParseColor("#7A5900");
    public static readonly Color SecondaryContainer = Color.ParseColor("#FFD84D");
    public static readonly Color OnSecondaryContainer = Color.ParseColor("#251A00");

    public static readonly Color Tertiary = Color.ParseColor("#E0352B");
    public static readonly Color Error = Color.ParseColor("#BA1A1A");
    public static readonly Color ErrorContainer = Color.ParseColor("#FFDAD6");
    public static readonly Color Success = Color.ParseColor("#13804A");

    public static readonly Color Surface = Color.ParseColor("#FCFCFD");
    public static readonly Color SurfaceLowest = Color.ParseColor("#FFFFFF");
    public static readonly Color SurfaceLow = Color.ParseColor("#F5F6F8");
    public static readonly Color SurfaceContainer = Color.ParseColor("#EFF1F4");
    public static readonly Color SurfaceHigh = Color.ParseColor("#E3E6EA");
    public static readonly Color OnSurface = Color.ParseColor("#181C22");
    public static readonly Color OnSurfaceVariant = Color.ParseColor("#434750");
    public static readonly Color Outline = Color.ParseColor("#737782");
    public static readonly Color OutlineVariant = Color.ParseColor("#C6C9D1");

    // Inabel weave
    public static readonly Color Indigo = Color.ParseColor("#1F4FE0");
    public static readonly Color Madder = Color.ParseColor("#E0352B");
    public static readonly Color Buri = Color.ParseColor("#F5B800");
    public static readonly Color Abaca = Color.ParseColor("#FFF1CC");

    public static Color For(RequestStatus s) => s switch
    {
        RequestStatus.Submitted => Primary,
        RequestStatus.UnderReview => Tertiary,
        RequestStatus.ForPayment => Secondary,
        RequestStatus.Processing => Primary,
        RequestStatus.ReadyForPickup => Success,
        RequestStatus.Rejected => Error,
        _ => OnSurfaceVariant
    };

    public static Color For(PaymentStatus s) => s switch
    {
        PaymentStatus.PendingVerification => Secondary,
        PaymentStatus.Paid => Success,
        PaymentStatus.Rejected => Error,
        _ => Primary
    };
}

/// <summary>Bricolage Grotesque (variable font in Assets/fonts) at any weight.</summary>
public static class Fonts
{
    static readonly Dictionary<int, Typeface> Cache = new();
    public static AssetManager Assets { get; set; }

    public static Typeface Get(int weight)
    {
        if (Cache.TryGetValue(weight, out var cached)) return cached;

        Typeface tf = null;
        try
        {
            tf = new Typeface.Builder(Assets, "fonts/Bricolage.ttf")
                .SetFontVariationSettings($"'wght' {weight}")
                .Build();
        }
        catch (Exception)
        {
            tf = null;
        }

        tf ??= Typeface.Create(Typeface.Default, weight >= 600 ? TypefaceStyle.Bold : TypefaceStyle.Normal);
        Cache[weight] = tf;
        return tf;
    }
}
