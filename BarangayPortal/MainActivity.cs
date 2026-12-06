using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.Activity;
using AndroidX.AppCompat.App;
using AndroidX.Core.View;
using Google.Android.Material.BottomNavigation;
using Google.Android.Material.Navigation;
using BarangayPortal.Data;
using BarangayPortal.Screens;
using BarangayPortal.UI;
using CSL = Android.Content.Res.ColorStateList;

namespace BarangayPortal;

public enum Role { None, Resident, Staff }

/// <summary>Who is using the app right now.</summary>
public static class AppState
{
    public static Role Role { get; set; }
    public static int ResidentId { get; set; }

    // Demo staff account. Replace with real accounts before using this in a barangay.
    public const string StaffPin = "1234";
    public const string StaffName = "R. Santos";
}

/// <summary>
/// The only Activity. Screens are plain C# classes that build their views in code;
/// this class keeps a back stack of them and shows the bottom navigation for the current role.
/// </summary>
[Activity(Label = "e-Serbisyo", MainLauncher = true, Exported = true,
    Theme = "@style/Theme.Material3.Light.NoActionBar",
    ScreenOrientation = ScreenOrientation.Portrait,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode)]
public class MainActivity : AppCompatActivity
{
    readonly Stack<Screen> stack = new();
    readonly List<(string Title, IconDef Icon, Func<Screen> Make)> tabs = new();
    FrameLayout content;
    BottomNavigationView nav;
    bool changingTabs;

    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        K.Ctx = this;
        Fonts.Assets = Assets;

        var dbPath = System.IO.Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "barangay.db3");
        Db.Init(dbPath);

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Palette.Surface);

        // The woven band: once, at the top of every screen.
        root.AddView(new View(this) { Background = new WeaveDrawable() }, new LinearLayout.LayoutParams(K.Match, K.Dp(14)));

        content = new FrameLayout(this);
        root.AddView(content, new LinearLayout.LayoutParams(K.Match, 0, 1f));

        nav = new BottomNavigationView(this);
        nav.SetBackgroundColor(Palette.SurfaceContainer);
        nav.ItemIconTintList = null; // keep the duotone colors
        nav.ItemActiveIndicatorColor = CSL.ValueOf(Palette.SecondaryContainer);
        nav.ItemTextColor = CSL.ValueOf(Palette.OnSurface);
        nav.LabelVisibilityMode = NavigationBarView.LabelVisibilityLabeled;
        nav.SetOnItemSelectedListener(new NavListener(this));
        root.AddView(nav, new LinearLayout.LayoutParams(K.Match, K.Wrap));

        SetContentView(root);

        // Edge-to-edge: pad for the status bar, navigation bar and keyboard.
        ViewCompat.SetOnApplyWindowInsetsListener(root, new InsetsListener());
        WindowCompat.GetInsetsController(Window, Window.DecorView).AppearanceLightStatusBars = true;

        OnBackPressedDispatcher.AddCallback(this, new BackHandler(this));

        ShowWelcome();
    }

    // ───────────── Roles ─────────────

    public void ShowWelcome()
    {
        AppState.Role = Role.None;
        nav.Visibility = ViewStates.Gone;
        stack.Clear();
        Push(new WelcomeScreen());
    }

    public void StartResident(int residentId)
    {
        AppState.Role = Role.Resident;
        AppState.ResidentId = residentId;
        SetTabs(
            ("Home", Icons.Home, () => new ResidentHomeScreen()),
            ("Requests", Icons.Requests, () => new MyRequestsScreen()),
            ("Account", Icons.Account, () => new ProfileScreen()));
    }

    public void StartStaff()
    {
        AppState.Role = Role.Staff;
        SetTabs(
            ("Requests", Icons.Requests, () => new StaffRequestsScreen()),
            ("Residents", Icons.Residents, () => new ResidentsScreen()),
            ("Documents", Icons.Document, () => new DocumentTypesScreen()),
            ("Payments", Icons.Payments, () => new PaymentsScreen()));
    }

    void SetTabs(params (string Title, IconDef Icon, Func<Screen> Make)[] items)
    {
        changingTabs = true;
        tabs.Clear();
        tabs.AddRange(items);
        nav.Menu.Clear();
        for (int i = 0; i < items.Length; i++)
            nav.Menu.Add(0, i, i, items[i].Title).SetIcon(new DuotoneIcon(items[i].Icon, K.Dp(24)));
        nav.Visibility = ViewStates.Visible;
        nav.SelectedItemId = 0;
        changingTabs = false;
        OpenTab(0);
    }

    public void OpenTab(int index)
    {
        if (index < 0 || index >= tabs.Count) return;
        stack.Clear();
        Push(tabs[index].Make());
    }

    /// <summary>Switch tabs from code (also moves the bottom-bar highlight).</summary>
    public void SelectTab(int index)
    {
        changingTabs = true;
        nav.SelectedItemId = index;
        changingTabs = false;
        OpenTab(index);
    }

    internal bool OnTabSelected(int index)
    {
        if (!changingTabs) OpenTab(index);
        return true;
    }

    // ───────────── Navigation ─────────────

    public void Push(Screen screen)
    {
        screen.A = this;
        stack.Push(screen);
        Render();
    }

    /// <summary>Replace the current screen (e.g., after submitting a form).</summary>
    public void Replace(Screen screen)
    {
        if (stack.Count > 0) stack.Pop();
        Push(screen);
    }

    public bool GoBack()
    {
        if (stack.Count <= 1) return false;
        stack.Pop();
        Render();
        return true;
    }

    /// <summary>Rebuild the current screen with fresh data.</summary>
    public void Reload() => Render();

    void Render()
    {
        content.RemoveAllViews();
        var view = stack.Peek().Build();
        content.AddView(view, new FrameLayout.LayoutParams(K.Match, K.Match));
    }

    // ───────────── Listeners ─────────────

    class NavListener : Java.Lang.Object, NavigationBarView.IOnItemSelectedListener
    {
        readonly MainActivity activity;
        public NavListener(MainActivity activity) => this.activity = activity;
        public bool OnNavigationItemSelected(IMenuItem item) => activity.OnTabSelected(item.ItemId);
    }

    class BackHandler : OnBackPressedCallback
    {
        readonly MainActivity activity;
        public BackHandler(MainActivity activity) : base(true) => this.activity = activity;

        public override void HandleOnBackPressed()
        {
            if (!activity.GoBack()) activity.Finish();
        }
    }

    class InsetsListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat OnApplyWindowInsets(View v, WindowInsetsCompat insets)
        {
            var bars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.Ime());
            v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            return WindowInsetsCompat.Consumed;
        }
    }
}
