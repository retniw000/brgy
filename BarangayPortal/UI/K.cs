using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Graphics.Drawables.Shapes;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Widget;
using Google.Android.Material.Button;
using Google.Android.Material.Dialog;
using Google.Android.Material.TextField;
using BarangayPortal.Data;
using CSL = Android.Content.Res.ColorStateList;
using JString = Java.Lang.String;
using MChip = Google.Android.Material.Chip.Chip;

namespace BarangayPortal.UI;

public enum Btn { Filled, Tonal, Outlined, Text, Danger }

/// <summary>
/// UI kit: every screen is built in C# from these helpers (no XML layouts).
/// Shapes follow the Figma file: 6dp buttons, 12dp panels, duotone icons, Bricolage type.
/// </summary>
public static class K
{
    public const int Match = ViewGroup.LayoutParams.MatchParent;
    public const int Wrap = ViewGroup.LayoutParams.WrapContent;

    public static Context Ctx { get; set; }

    public static int Dp(float value) => (int)Math.Round(value * Ctx.Resources.DisplayMetrics.Density);

    // ───────────── Layout ─────────────

    public static LinearLayout Col(int gapDp = 0)
    {
        var l = new LinearLayout(Ctx) { Orientation = Orientation.Vertical };
        if (gapDp > 0) { l.SetDividerDrawable(Gap(Dp(gapDp))); l.ShowDividers = ShowDividers.Middle; }
        return l;
    }

    public static LinearLayout Row(int gapDp = 0)
    {
        var l = new LinearLayout(Ctx) { Orientation = Orientation.Horizontal };
        l.SetGravity(GravityFlags.CenterVertical);
        if (gapDp > 0) { l.SetDividerDrawable(Gap(Dp(gapDp))); l.ShowDividers = ShowDividers.Middle; }
        return l;
    }

    static Drawable Gap(int px)
    {
        var d = new ShapeDrawable(new RectShape());
        d.SetIntrinsicWidth(px);
        d.SetIntrinsicHeight(px);
        d.Paint.Color = Color.Transparent;
        return d;
    }

    /// <summary>Adds a child with LinearLayout params. Width/height in px (use Match/Wrap or Dp()).</summary>
    public static T Put<T>(this ViewGroup parent, T child, int width = Match, int height = Wrap, float weight = 0,
        int marginTopDp = 0) where T : View
    {
        var lp = new LinearLayout.LayoutParams(width, height, weight);
        if (marginTopDp != 0) lp.TopMargin = Dp(marginTopDp);
        parent.AddView(child, lp);
        return child;
    }

    public static GradientDrawable Shape(Color fill, float radiusDp, Color? stroke = null, float strokeDp = 1)
    {
        var g = new GradientDrawable();
        g.SetColor(fill);
        g.SetCornerRadius(Dp(radiusDp));
        if (stroke.HasValue) g.SetStroke(Dp(strokeDp), stroke.Value);
        return g;
    }

    // ───────────── Text ─────────────

    public static TextView Text(string text, float sp, int weight = 400, Color? color = null)
    {
        var t = new TextView(Ctx) { Text = text ?? "" };
        t.SetTextSize(ComplexUnitType.Sp, sp);
        t.Typeface = Fonts.Get(weight);
        t.SetTextColor(color ?? Palette.OnSurface);
        return t;
    }

    public static TextView Muted(string text, float sp = 14) => Text(text, sp, 400, Palette.OnSurfaceVariant);

    public static TextView SectionTitle(string text) => Text(text, 18, 600);

    public static TextView Status(RequestStatus s) => Text(StatusText.Label(s), 14, 600, Palette.For(s));

    // ───────────── Containers ─────────────

    /// <summary>White rounded panel with a hairline border.</summary>
    public static LinearLayout Panel(int padDp = 16, int gapDp = 10)
    {
        var p = Col(gapDp);
        p.Background = Shape(Palette.SurfaceLowest, 12, Palette.OutlineVariant);
        p.SetPadding(Dp(padDp), Dp(padDp), Dp(padDp), Dp(padDp));
        p.ClipToOutline = true;
        return p;
    }

    /// <summary>Panel that holds full-width list rows.</summary>
    public static LinearLayout ListPanel()
    {
        var p = Col();
        p.Background = Shape(Palette.SurfaceLowest, 12, Palette.OutlineVariant);
        p.SetPadding(0, Dp(4), 0, Dp(4));
        p.ClipToOutline = true;
        return p;
    }

    /// <summary>Scrollable screen with a header (title, optional subtitle, back button, trailing action).</summary>
    public static ScrollView Page(string title, string subtitle, Action onBack, out LinearLayout body, View action = null)
    {
        var scroll = new ScrollView(Ctx) { FillViewport = true };
        scroll.SetBackgroundColor(Palette.Surface);
        var column = Col();
        scroll.AddView(column, new FrameLayout.LayoutParams(Match, Wrap));

        var head = Row(4);
        if (onBack != null)
        {
            head.SetPadding(Dp(6), Dp(10), Dp(16), Dp(4));
            head.Put(IconButton(Icons.Back, onBack), Dp(44), Dp(44));
        }
        else head.SetPadding(Dp(20), Dp(16), Dp(16), Dp(4));

        var titles = Col();
        titles.Put(Text(title, onBack == null ? 28 : 22, 600));
        if (!string.IsNullOrEmpty(subtitle)) titles.Put(Muted(subtitle));
        head.Put(titles, 0, Wrap, 1);
        if (action != null) head.Put(action, Wrap, Wrap);
        column.Put(head);

        body = Col(12);
        body.SetPadding(Dp(16), Dp(10), Dp(16), Dp(28));
        column.Put(body);
        return scroll;
    }

    public static TextView Empty(string text)
    {
        var t = Muted(text);
        t.Gravity = GravityFlags.Center;
        t.SetPadding(Dp(16), Dp(28), Dp(16), Dp(28));
        return t;
    }

    // ───────────── Icons ─────────────

    public static ImageView Icon(IconDef def, int sizeDp = 24, Color? stroke = null)
    {
        var img = new ImageView(Ctx);
        img.SetImageDrawable(new DuotoneIcon(def, Dp(sizeDp), stroke));
        return img;
    }

    public static ImageView IconButton(IconDef def, Action onClick)
    {
        var img = Icon(def, 24);
        img.SetScaleType(ImageView.ScaleType.Center);
        var mask = new GradientDrawable();
        mask.SetShape(ShapeType.Oval);
        mask.SetColor(Color.White);
        img.Background = new RippleDrawable(CSL.ValueOf(Color.Argb(30, 24, 28, 34)), null, mask);
        img.Clickable = true;
        img.Click += (s, e) => onClick();
        return img;
    }

    // ───────────── Buttons ─────────────

    public static MaterialButton Button(string label, Btn kind, Action onClick)
    {
        var b = new MaterialButton(Ctx) { Text = label };
        b.Typeface = Fonts.Get(600);
        b.SetTextSize(ComplexUnitType.Sp, 15);
        b.SetAllCaps(false);
        b.CornerRadius = Dp(6);
        b.InsetTop = 0;
        b.InsetBottom = 0;
        b.SetMinHeight(Dp(48));
        b.SetPadding(Dp(18), 0, Dp(18), 0);
        b.StateListAnimator = null;
        b.Elevation = 0;
        b.RippleColor = CSL.ValueOf(Color.Argb(40, 255, 255, 255));

        switch (kind)
        {
            case Btn.Filled:
                b.BackgroundTintList = CSL.ValueOf(Palette.Primary);
                b.SetTextColor(Palette.OnPrimary);
                break;
            case Btn.Tonal:
                b.BackgroundTintList = CSL.ValueOf(Palette.SecondaryContainer);
                b.SetTextColor(Palette.OnSecondaryContainer);
                b.RippleColor = CSL.ValueOf(Color.Argb(30, 0, 0, 0));
                break;
            case Btn.Outlined:
                b.BackgroundTintList = CSL.ValueOf(Color.Transparent);
                b.StrokeColor = CSL.ValueOf(Palette.Outline);
                b.StrokeWidth = Dp(1);
                b.SetTextColor(Palette.OnSurface);
                b.RippleColor = CSL.ValueOf(Color.Argb(30, 0, 0, 0));
                break;
            case Btn.Danger:
                b.BackgroundTintList = CSL.ValueOf(Color.Transparent);
                b.StrokeColor = CSL.ValueOf(Palette.Error);
                b.StrokeWidth = Dp(1);
                b.SetTextColor(Palette.Error);
                b.RippleColor = CSL.ValueOf(Color.Argb(30, 186, 26, 26));
                break;
            case Btn.Text:
                b.BackgroundTintList = CSL.ValueOf(Color.Transparent);
                b.SetTextColor(Palette.Primary);
                b.RippleColor = CSL.ValueOf(Color.Argb(30, 31, 79, 224));
                b.SetPadding(Dp(8), 0, Dp(8), 0);
                break;
        }

        b.Click += (s, e) => onClick?.Invoke();
        return b;
    }

    // ───────────── Inputs ─────────────

    public static TextInputLayout Field(string hint, string value, out TextInputEditText edit,
        InputTypes type = InputTypes.ClassText | InputTypes.TextFlagCapSentences)
    {
        var box = new TextInputLayout(Ctx)
        {
            BoxBackgroundMode = TextInputLayout.BoxBackgroundOutline,
            Hint = hint
        };
        float r = Dp(6);
        box.SetBoxCornerRadii(r, r, r, r);
        box.SetBoxStrokeColorStateList(CSL.ValueOf(Palette.Primary));
        box.HintTextColor = CSL.ValueOf(Palette.Primary);
        box.DefaultHintTextColor = CSL.ValueOf(Palette.OnSurfaceVariant);
        box.Typeface = Fonts.Get(400);

        edit = new TextInputEditText(box.Context) { Text = value ?? "" };
        edit.InputType = type;
        edit.Typeface = Fonts.Get(400);
        edit.SetTextSize(ComplexUnitType.Sp, 16);
        edit.SetTextColor(Palette.OnSurface);
        box.AddView(edit, new LinearLayout.LayoutParams(Match, Wrap));
        return box;
    }

    /// <summary>Read-only field that opens a list to choose from.</summary>
    public static TextInputLayout Picker(string hint, string[] options, int selected, Action<int> onPick, out TextInputEditText edit)
    {
        var box = Field(hint, selected >= 0 && selected < options.Length ? options[selected] : "", out edit);
        var e = edit;
        e.InputType = InputTypes.Null;
        e.Focusable = false;
        e.FocusableInTouchMode = false;
        e.Clickable = true;
        e.LongClickable = false;
        e.Click += (s, a) => Choose(hint, options, i =>
        {
            e.Text = options[i];
            onPick(i);
        });
        return box;
    }

    /// <summary>Read-only field that runs an action when tapped (e.g., open a date picker).</summary>
    public static TextInputLayout TapField(string hint, string value, Action onTap, out TextInputEditText edit)
    {
        var box = Field(hint, value, out edit);
        edit.InputType = InputTypes.Null;
        edit.Focusable = false;
        edit.FocusableInTouchMode = false;
        edit.Clickable = true;
        edit.Click += (s, a) => onTap();
        return box;
    }

    public static CheckBox Check(string label, bool value)
    {
        var c = new CheckBox(Ctx) { Text = label, Checked = value };
        c.Typeface = Fonts.Get(400);
        c.SetTextSize(ComplexUnitType.Sp, 16);
        c.SetTextColor(Palette.OnSurface);
        c.ButtonTintList = CSL.ValueOf(Palette.Primary);
        return c;
    }

    public static MChip Chip(string text, bool on, Action onClick)
    {
        var c = new MChip(Ctx) { Text = text };
        c.Checkable = true;
        c.Checked = on;
        c.CheckedIconVisible = false;
        c.ChipCornerRadius = Dp(8);
        c.ChipBackgroundColor = new CSL(
            new[] { new[] { Android.Resource.Attribute.StateChecked }, new int[0] },
            new int[] { Palette.SecondaryContainer.ToArgb(), Palette.SurfaceLowest.ToArgb() });
        c.ChipStrokeWidth = Dp(1);
        c.ChipStrokeColor = CSL.ValueOf(Palette.OutlineVariant);
        c.SetTextColor(Palette.OnSurface);
        c.Typeface = Fonts.Get(600);
        c.Click += (s, e) => onClick();
        return c;
    }

    public static HorizontalScrollView ChipRow(params View[] chips)
    {
        var scroll = new HorizontalScrollView(Ctx) { HorizontalScrollBarEnabled = false };
        var row = Row(8);
        foreach (var c in chips) row.Put(c, Wrap, Wrap);
        scroll.AddView(row, new FrameLayout.LayoutParams(Wrap, Wrap));
        return scroll;
    }

    // ───────────── Rows ─────────────

    /// <summary>A Material-style list row: icon, overline, title, supporting text, trailing text, chevron.</summary>
    public static LinearLayout ListRow(string title, string subtitle, Action onClick = null, IconDef icon = null,
        string overline = null, Color? overlineColor = null, string trailing = null, bool highlight = false)
    {
        var row = Row(14);
        row.SetPadding(Dp(16), Dp(12), Dp(12), Dp(12));
        var bg = Shape(highlight ? Palette.SecondaryContainer : Palette.SurfaceLowest, 0);
        row.Background = onClick == null ? (Drawable)bg : new RippleDrawable(CSL.ValueOf(Color.Argb(28, 24, 28, 34)), bg, null);

        if (icon != null) row.Put(Icon(icon), Dp(24), Dp(24));

        var texts = Col(1);
        if (!string.IsNullOrEmpty(overline)) texts.Put(Text(overline, 13, 600, overlineColor ?? Palette.OnSurfaceVariant));
        texts.Put(Text(title, 16, 500));
        if (!string.IsNullOrEmpty(subtitle)) texts.Put(Muted(subtitle));
        row.Put(texts, 0, Wrap, 1);

        if (!string.IsNullOrEmpty(trailing)) row.Put(Text(trailing, 14, 600, Palette.OnSurfaceVariant), Wrap, Wrap);

        if (onClick != null)
        {
            row.Put(Icon(Icons.Chevron, 18, Palette.Outline), Dp(18), Dp(18));
            row.Clickable = true;
            row.Click += (s, e) => onClick();
        }
        return row;
    }

    /// <summary>Label on the left, value on the right.</summary>
    public static LinearLayout Info(string label, string value, Color? valueColor = null)
    {
        var row = Row(12);
        row.SetGravity(GravityFlags.Top);
        row.Put(Muted(label), Dp(104), Wrap);
        row.Put(Text(string.IsNullOrWhiteSpace(value) ? "—" : value, 15, 500, valueColor), 0, Wrap, 1);
        return row;
    }

    /// <summary>Six-step progress bar for the request workflow.</summary>
    public static LinearLayout Progress(RequestStatus status)
    {
        string[] names = { "Sent", "Review", "Payment", "Printing", "Ready", "Released" };
        int current = status switch
        {
            RequestStatus.Submitted => 0,
            RequestStatus.UnderReview => 1,
            RequestStatus.ForPayment => 2,
            RequestStatus.Processing => 3,
            RequestStatus.ReadyForPickup => 4,
            RequestStatus.Released => 5,
            _ => -1
        };

        var row = Row(4);
        row.SetGravity(GravityFlags.Top);
        for (int i = 0; i < names.Length; i++)
        {
            bool done = i < current || status == RequestStatus.Released;
            bool now = i == current && status != RequestStatus.Released;
            var step = Col(6);
            var bar = new View(Ctx) { Background = Shape(done ? Palette.Primary : now ? Palette.Buri : Palette.SurfaceHigh, 3) };
            step.Put(bar, Match, Dp(6));
            step.Put(Text(names[i], 11, now ? 700 : 500, done || now ? Palette.OnSurface : Palette.OnSurfaceVariant));
            row.Put(step, 0, Wrap, 1);
        }
        return row;
    }

    // ───────────── Dialogs & messages ─────────────

    public static void Toast(string message) =>
        Android.Widget.Toast.MakeText(Ctx, message, ToastLength.Short).Show();

    public static void Choose(string title, string[] options, Action<int> onPick)
    {
        new MaterialAlertDialogBuilder(Ctx)
            .SetTitle(new JString(title))
            .SetItems(options.Select(o => (Java.Lang.ICharSequence)new JString(o)).ToArray(), new DialogClick(onPick))
            .Show();
    }

    public static void Confirm(string title, string message, string okLabel, Action onOk)
    {
        new MaterialAlertDialogBuilder(Ctx)
            .SetTitle(new JString(title))
            .SetMessage(new JString(message))
            .SetNegativeButton(new JString("Back"), new DialogClick(_ => { }))
            .SetPositiveButton(new JString(okLabel), new DialogClick(_ => onOk()))
            .Show();
    }

    public static void Prompt(string title, string hint, InputTypes type, string okLabel, Action<string> onOk)
    {
        var wrap = Col();
        wrap.SetPadding(Dp(20), Dp(8), Dp(20), 0);
        wrap.Put(Field(hint, "", out var edit, type));
        new MaterialAlertDialogBuilder(Ctx)
            .SetTitle(new JString(title))
            .SetView(wrap)
            .SetNegativeButton(new JString("Back"), new DialogClick(_ => { }))
            .SetPositiveButton(new JString(okLabel), new DialogClick(_ => onOk(edit.Text ?? "")))
            .Show();
    }

    /// <summary>Runs a data action; shows rule violations as a message instead of crashing.</summary>
    public static bool Try(Action action, string doneMessage = null)
    {
        try
        {
            action();
            if (doneMessage != null) Toast(doneMessage);
            return true;
        }
        catch (RuleException ex)
        {
            Toast(ex.Message);
        }
        catch (SQLite.SQLiteException ex)
        {
            Toast("Couldn't save: " + ex.Message);
        }
        return false;
    }
}

class DialogClick : Java.Lang.Object, Android.Content.IDialogInterfaceOnClickListener
{
    readonly Action<int> action;
    public DialogClick(Action<int> action) => this.action = action;
    public void OnClick(Android.Content.IDialogInterface dialog, int which) => action?.Invoke(which);
}
