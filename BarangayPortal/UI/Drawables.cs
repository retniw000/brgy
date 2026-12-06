using System.Globalization;
using System.Text.RegularExpressions;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Runtime;
using Android.Views;
using APath = Android.Graphics.Path;

namespace BarangayPortal.UI;

/// <summary>Very small SVG path reader (M L H V C Z, absolute and relative) for the icon set.</summary>
public static class SvgPath
{
    static readonly Regex Token = new(@"[MLHVCZmlhvcz]|-?\d*\.?\d+(?:[eE][-+]?\d+)?", RegexOptions.Compiled);

    public static APath Parse(string d)
    {
        var path = new APath();
        var tokens = Token.Matches(d).Select(m => m.Value).ToList();
        int i = 0;
        char cmd = 'M';
        float x = 0, y = 0, startX = 0, startY = 0;

        float Num() => float.Parse(tokens[i++], CultureInfo.InvariantCulture);
        bool NextIsNumber() => i < tokens.Count && !char.IsLetter(tokens[i][0]);

        while (i < tokens.Count)
        {
            if (char.IsLetter(tokens[i][0])) cmd = tokens[i++][0];
            bool rel = char.IsLower(cmd);
            switch (char.ToUpperInvariant(cmd))
            {
                case 'M':
                    {
                        float nx = Num(), ny = Num();
                        if (rel) { nx += x; ny += y; }
                        path.MoveTo(nx, ny);
                        x = startX = nx; y = startY = ny;
                        cmd = rel ? 'l' : 'L'; // extra pairs after M are line-tos
                        break;
                    }
                case 'L':
                    {
                        float nx = Num(), ny = Num();
                        if (rel) { nx += x; ny += y; }
                        path.LineTo(nx, ny);
                        x = nx; y = ny;
                        break;
                    }
                case 'H':
                    {
                        float nx = Num();
                        if (rel) nx += x;
                        path.LineTo(nx, y);
                        x = nx;
                        break;
                    }
                case 'V':
                    {
                        float ny = Num();
                        if (rel) ny += y;
                        path.LineTo(x, ny);
                        y = ny;
                        break;
                    }
                case 'C':
                    {
                        float x1 = Num(), y1 = Num(), x2 = Num(), y2 = Num(), nx = Num(), ny = Num();
                        if (rel) { x1 += x; y1 += y; x2 += x; y2 += y; nx += x; ny += y; }
                        path.CubicTo(x1, y1, x2, y2, nx, ny);
                        x = nx; y = ny;
                        break;
                    }
                case 'Z':
                    path.Close();
                    x = startX; y = startY;
                    if (NextIsNumber()) cmd = 'L';
                    break;
                default:
                    i++;
                    break;
            }
        }
        return path;
    }
}

/// <summary>A duotone icon: shapes filled with a soft brand tint, then outlined.</summary>
public class IconDef
{
    public List<APath> Fill { get; } = new();
    public List<APath> Stroke { get; } = new();

    public IconDef F(string d) { Fill.Add(SvgPath.Parse(d)); return this; }
    public IconDef S(string d) { Stroke.Add(SvgPath.Parse(d)); return this; }
    public IconDef FS(string d) { F(d); return S(d); }

    public IconDef Circle(float cx, float cy, float r, bool fill = true)
    {
        var p = new APath();
        p.AddCircle(cx, cy, r, APath.Direction.Cw);
        if (fill) Fill.Add(p);
        Stroke.Add(p);
        return this;
    }

    public IconDef Rect(float x, float y, float w, float h, float r, bool fill = true)
    {
        var p = new APath();
        p.AddRoundRect(new RectF(x, y, x + w, y + h), r, r, APath.Direction.Cw);
        if (fill) Fill.Add(p);
        Stroke.Add(p);
        return this;
    }
}

/// <summary>The app's icon set, drawn on a 24×24 grid (same shapes as the Figma duotone icons).</summary>
public static class Icons
{
    const string Doc = "M14 3 L7 3 C5.9 3 5 3.9 5 5 L5 19 C5 20.1 5.9 21 7 21 L17 21 C18.1 21 19 20.1 19 19 L19 8 Z";

    public static readonly IconDef Home = new IconDef()
        .FS("M4 10.5 L12 4 L20 10.5 L20 20 C20 20.6 19.6 21 19 21 L15 21 L15 15 L9 15 L9 21 L5 21 C4.4 21 4 20.6 4 20 Z");

    public static readonly IconDef Requests = new IconDef()
        .F("M3 13 L8 13 L9.5 15.5 L14.5 15.5 L16 13 L21 13 L21 18 C21 19.1 20.1 20 19 20 L5 20 C3.9 20 3 19.1 3 18 Z")
        .Rect(3, 4, 18, 16, 2, fill: false)
        .S("M3 13 L8 13 L9.5 15.5 L14.5 15.5 L16 13 L21 13");

    public static readonly IconDef Document = new IconDef()
        .FS(Doc).S("M14 3 L14 8 L19 8").S("M9 13 L15 13").S("M9 17 L13 17");

    public static readonly IconDef File = new IconDef()
        .FS(Doc).S("M14 3 L14 8 L19 8").S("M9 14 L11 16 L15 12");

    public static readonly IconDef Payments = new IconDef()
        .Circle(12, 12, 9)
        .S("M10 17 L10 7 L13 7 C14.4 7 15.5 8.1 15.5 9.5 C15.5 10.9 14.4 12 13 12 L10 12")
        .S("M8 9 L16 9").S("M8 11 L16 11");

    public static readonly IconDef Residents = new IconDef()
        .Circle(9, 8, 3.5f)
        .FS("M3 20 C3 16.7 5.7 14 9 14 C12.3 14 15 16.7 15 20 Z")
        .S("M16 4.6 C17.6 5 18.6 6.4 18.6 8 C18.6 9.6 17.6 11 16 11.4")
        .S("M18 14.3 C19.8 15.2 21 17.1 21 19.2");

    public static readonly IconDef Account = new IconDef()
        .Circle(12, 12, 9)
        .Circle(12, 10, 3, fill: false)
        .S("M6.5 18.5 C7.7 16.5 9.7 15.5 12 15.5 C14.3 15.5 16.3 16.5 17.5 18.5");

    public static readonly IconDef Done = new IconDef()
        .Circle(12, 12, 9).S("M8 12 L11 15 L16 9");

    public static readonly IconDef WalkIn = new IconDef()
        .Circle(10, 8, 4)
        .S("M3 21 C3 17.1 6.1 14 10 14 C13.9 14 17 17.1 17 21")
        .S("M19 7 L19 13").S("M16 10 L22 10");

    public static readonly IconDef Plus = new IconDef().S("M12 5 L12 19").S("M5 12 L19 12");
    public static readonly IconDef Back = new IconDef().S("M15 5 L8 12 L15 19");
    public static readonly IconDef Chevron = new IconDef().S("M9 6 L15 12 L9 18");
    public static readonly IconDef SignOut = new IconDef()
        .S("M10 4 L6 4 C4.9 4 4 4.9 4 6 L4 18 C4 19.1 4.9 20 6 20 L10 20")
        .S("M14 8 L18 12 L14 16").S("M18 12 L9 12");
}

public class DuotoneIcon : Drawable
{
    readonly IconDef def;
    readonly int size;
    readonly Color stroke;
    readonly Color fill;

    public DuotoneIcon(IconDef def, int sizePx, Color? stroke = null, Color? fill = null)
    {
        this.def = def;
        size = sizePx;
        this.stroke = stroke ?? Palette.OnSurface;
        var f = fill ?? Palette.Primary;
        this.fill = Color.Argb(76, f.R, f.G, f.B); // ~30% tint
    }

    protected DuotoneIcon(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

    public override int IntrinsicWidth => size;
    public override int IntrinsicHeight => size;

    public override void Draw(Canvas canvas)
    {
        var b = Bounds;
        float scale = Math.Min(b.Width(), b.Height()) / 24f;
        canvas.Save();
        canvas.Translate(b.Left, b.Top);
        canvas.Scale(scale, scale);

        using var fillPaint = new Paint(PaintFlags.AntiAlias) { Color = fill };
        fillPaint.SetStyle(Paint.Style.Fill);
        foreach (var p in def.Fill) canvas.DrawPath(p, fillPaint);

        using var strokePaint = new Paint(PaintFlags.AntiAlias)
        {
            Color = stroke,
            StrokeWidth = 1.75f,
            StrokeCap = Paint.Cap.Round,
            StrokeJoin = Paint.Join.Round
        };
        strokePaint.SetStyle(Paint.Style.Stroke);
        foreach (var p in def.Stroke) canvas.DrawPath(p, strokePaint);

        canvas.Restore();
    }

    public override void SetAlpha(int alpha) { }
    public override void SetColorFilter(ColorFilter colorFilter) { }
    public override int Opacity => (int)Format.Translucent;
}

/// <summary>Ilocano inabel-inspired woven band, used once per screen (top of the app).</summary>
public class WeaveDrawable : Drawable
{
    public WeaveDrawable() { }
    protected WeaveDrawable(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

    public override void Draw(Canvas canvas)
    {
        var b = Bounds;
        float s = b.Height() / 18f;
        using var paint = new Paint(PaintFlags.AntiAlias);

        paint.Color = Palette.Abaca;
        canvas.DrawRect(b.Left, b.Top, b.Right, b.Bottom, paint);
        paint.Color = Palette.Indigo;
        canvas.DrawRect(b.Left, b.Top, b.Right, b.Top + 1.5f * s, paint);
        canvas.DrawRect(b.Left, b.Bottom - 1.5f * s, b.Right, b.Bottom, paint);

        for (float x = b.Left; x < b.Right + 32 * s; x += 32 * s)
        {
            Diamond(canvas, paint, x + 16 * s, b.Top + 9 * s, 8 * s, 6 * s, Palette.Indigo);
            Diamond(canvas, paint, x + 16 * s, b.Top + 9 * s, 3.3f * s, 2.5f * s, Palette.Madder);
            Diamond(canvas, paint, x, b.Top + 9 * s, 4 * s, 6 * s, Palette.Buri);
        }
    }

    static void Diamond(Canvas c, Paint p, float cx, float cy, float rx, float ry, Color color)
    {
        using var path = new APath();
        path.MoveTo(cx, cy - ry);
        path.LineTo(cx + rx, cy);
        path.LineTo(cx, cy + ry);
        path.LineTo(cx - rx, cy);
        path.Close();
        p.Color = color;
        c.DrawPath(path, p);
    }

    public override void SetAlpha(int alpha) { }
    public override void SetColorFilter(ColorFilter colorFilter) { }
    public override int Opacity => (int)Format.Opaque;
}

/// <summary>Draws a real, scannable QR code (ZXing.Net) for the claim stub.</summary>
public class QrDrawable : Drawable
{
    readonly bool[,] cells;
    readonly int n;

    public QrDrawable(string text)
    {
        var matrix = new ZXing.QrCode.QRCodeWriter().encode(text, ZXing.BarcodeFormat.QR_CODE, 0, 0);
        n = matrix.Width;
        cells = new bool[n, n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                cells[x, y] = matrix[x, y];
    }

    protected QrDrawable(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

    public override void Draw(Canvas canvas)
    {
        var b = Bounds;
        float cell = Math.Min(b.Width(), b.Height()) / (float)n;
        using var paint = new Paint { Color = Palette.SurfaceLowest };
        canvas.DrawRect(b.Left, b.Top, b.Left + cell * n, b.Top + cell * n, paint);
        paint.Color = Palette.OnSurface;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (cells[x, y])
                    canvas.DrawRect(b.Left + x * cell, b.Top + y * cell, b.Left + (x + 1) * cell + 0.5f, b.Top + (y + 1) * cell + 0.5f, paint);
    }

    public override void SetAlpha(int alpha) { }
    public override void SetColorFilter(ColorFilter colorFilter) { }
    public override int Opacity => (int)Format.Opaque;
}

/// <summary>Dashed tear line for the claim stub.</summary>
public class DashedLine : View
{
    public DashedLine(Context context) : base(context) { }
    protected DashedLine(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        using var paint = new Paint(PaintFlags.AntiAlias) { Color = Palette.Outline, StrokeWidth = K.Dp(1.5f) };
        paint.SetStyle(Paint.Style.Stroke);
        paint.SetPathEffect(new DashPathEffect(new float[] { K.Dp(5), K.Dp(5) }, 0));
        canvas.DrawLine(0, Height / 2f, Width, Height / 2f, paint);
    }
}
