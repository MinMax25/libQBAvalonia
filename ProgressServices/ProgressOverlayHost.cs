using Avalonia.Controls;
namespace libQBAvalonia.ProgressServices;
/// <summary>Place this as the last child of a window's root Grid, spanning all rows and columns.</summary>
public sealed class ProgressOverlayHost : ContentControl
{
    public ProgressOverlayHost() { IsVisible = false; Focusable = true; }
}
