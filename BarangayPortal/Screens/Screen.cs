using Android.Views;

namespace BarangayPortal.Screens;

/// <summary>A screen builds its whole view tree in C# each time it is shown.</summary>
public abstract class Screen
{
    public MainActivity A { get; set; }
    public abstract View Build();

    /// <summary>Go back one screen (use as the header back action).</summary>
    protected void Back() => A.GoBack();
}
