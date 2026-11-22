using Avalonia.Controls;
namespace libQBAvalonia.ProgressServices;

public sealed class ProgressOverlayHost : ContentControl
{
    public ProgressOverlayHost() { IsVisible = false; Focusable = true; }
}
