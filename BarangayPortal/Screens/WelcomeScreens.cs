using Android.Text;
using Android.Views;
using Android.Widget;
using BarangayPortal.Data;
using BarangayPortal.UI;

namespace BarangayPortal.Screens;

/// <summary>Choose: resident or barangay staff.</summary>
public class WelcomeScreen : Screen
{
    public override View Build()
    {
        var page = K.Page("Barangay Maligaya", "Document requests", null, out var body);

        body.Put(Choice(Icons.Account, "I'm a resident", "Request a document and track it",
            () => A.Push(new ResidentPickScreen())));

        body.Put(Choice(Icons.Requests, "Barangay staff", "Review, collect payment, release",
            () => K.Prompt("Staff PIN", "PIN", InputTypes.ClassNumber | InputTypes.NumberVariationPassword, "Sign in", pin =>
            {
                if (pin == AppState.StaffPin) A.StartStaff();
                else K.Toast("Wrong PIN");
            })));

        body.Put(K.Text("Demo staff PIN: 1234", 13, 400, Palette.Outline), K.Match, K.Wrap, 0, 8);
        return page;
    }

    static LinearLayout Choice(IconDef icon, string title, string subtitle, Action onClick)
    {
        var p = K.Panel(18, 0);
        p.Orientation = Orientation.Horizontal;
        p.SetGravity(GravityFlags.CenterVertical);
        p.Background = new Android.Graphics.Drawables.RippleDrawable(
            Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Argb(28, 24, 28, 34)),
            K.Shape(Palette.SurfaceLowest, 12, Palette.OutlineVariant), null);

        var bubble = new FrameLayout(K.Ctx) { Background = K.Shape(Palette.PrimaryContainer, 24) };
        bubble.AddView(K.Icon(icon, 26), new FrameLayout.LayoutParams(K.Dp(26), K.Dp(26), GravityFlags.Center));
        p.Put(bubble, K.Dp(48), K.Dp(48));

        var texts = K.Col(2);
        texts.SetPadding(K.Dp(14), 0, 0, 0);
        texts.Put(K.Text(title, 18, 600));
        texts.Put(K.Muted(subtitle));
        p.Put(texts, 0, K.Wrap, 1);
        p.Put(K.Icon(Icons.Chevron, 20, Palette.Outline), K.Dp(20), K.Dp(20));

        p.Clickable = true;
        p.Click += (s, e) => onClick();
        return p;
    }
}

/// <summary>Demo sign-in: pick your resident record, or register.</summary>
public class ResidentPickScreen : Screen
{
    public override View Build()
    {
        var page = K.Page("Who's using the app?", "Pick your name or register", Back, out var body);

        body.Put(K.Button("Register as a new resident", Btn.Filled,
            () => A.Push(new ResidentFormScreen(0, id => A.StartResident(id)))));

        var list = K.ListPanel();
        foreach (var r in Repo.Residents())
        {
            var id = r.Id;
            list.Put(K.ListRow(r.FullName, r.FullAddress, () => A.StartResident(id), Icons.Account));
        }
        body.Put(list);
        return page;
    }
}
