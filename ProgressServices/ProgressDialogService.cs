using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace libQBAvalonia.ProgressServices;

public sealed class ProgressDialogService : IProgressDialogService
{
    private static readonly HashSet<Window> ActiveOwners = new();

    public async Task RunAsync(Window owner, ProgressOptions options, Func<IProgress<ProgressUpdate>, CancellationToken, Task> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(operation);
        if (!Dispatcher.UIThread.CheckAccess())
        {
            await Dispatcher.UIThread.InvokeAsync(() => RunOnUiAsync(owner, options, operation, cancellationToken));
            return;
        }
        await RunOnUiAsync(owner, options, operation, cancellationToken);
    }

    private static async Task RunOnUiAsync(Window owner, ProgressOptions options, Func<IProgress<ProgressUpdate>, CancellationToken, Task> operation, CancellationToken externalToken)
    {
        if (!owner.IsVisible) throw new InvalidOperationException("The owner window must be visible.");
        if (!ActiveOwners.Add(owner)) throw new InvalidOperationException("A progress operation is already active for this owner.");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        var state = new ProgressState(options, cancellation);
        ProgressOverlayHost? host = null;
        Window? dialog = null;
        Task? dialogTask = null;
        var disabled = new List<(Control Control, bool WasEnabled)>();
        var previousFocus = TopLevel.GetTopLevel(owner)?.FocusManager?.GetFocusedElement() as InputElement;
        // 直前の進捗の復元を待っている間に続けて実行した場合は、その復元先を引き継ぐ
        var pendingFocus = PendingFocusRestore.Take(owner);
        if (previousFocus == null || previousFocus == owner || previousFocus is ProgressOverlayHost) previousFocus = pendingFocus ?? previousFocus;
        bool finishing = false;
        bool alive = true;
        void OwnerClosed(object? sender, EventArgs args) => cancellation.Cancel();
        void Closing(object? sender, WindowClosingEventArgs args)
        {
            if (finishing) return;
            if (args.CloseReason is WindowCloseReason.OwnerWindowClosing or WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
            {
                cancellation.Cancel();
                return;
            }
            args.Cancel = true;
            state.RequestCancel();
        }
        void ModalKeys(object? sender, KeyEventArgs args)
        {
            if (args.Key == Key.Escape) { state.RequestCancel(); args.Handled = true; }
        }
        void BlockKeys(object? sender, KeyEventArgs args)
        {
            if (args.Key == Key.Escape) { state.RequestCancel(); args.Handled = true; }
            else if (args.Key == Key.Tab) { host?.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsVisible && b.IsEnabled)?.Focus(); args.Handled = true; }
        }
        try
        {
            owner.Closed += OwnerClosed;
            var view = new ProgressView { DataContext = state };
            if (options.Presentation == ProgressPresentation.Overlay)
            {
                host = owner.GetVisualDescendants().OfType<ProgressOverlayHost>().FirstOrDefault()
                    ?? throw new InvalidOperationException("The owner must contain a ProgressOverlayHost.");
                if (host.Parent is not Panel parent) throw new InvalidOperationException("ProgressOverlayHost must be a child of a Panel.");
                foreach (var child in parent.Children.OfType<Control>().Where(c => c != host))
                {
                    disabled.Add((child, child.IsEnabled));
                    child.SetCurrentValue(InputElement.IsEnabledProperty, false);
                }
                host.Content = new Grid { Background = new SolidColorBrush(Color.FromArgb(100, 0, 0, 0)), Children = { new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = new ContentControl { Content = view, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, MaxWidth = 440, Margin = new Thickness(16) } } } };
                host.IsVisible = true;
                owner.AddHandler(InputElement.KeyDownEvent, BlockKeys, RoutingStrategies.Tunnel);
                host.Focus();
            }
            else
            {
                dialog = new Window { Title = options.Title, Content = new ScrollViewer { Content = view, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }, Width = Math.Min(440, owner.Bounds.Width), MaxHeight = Math.Max(200, owner.Bounds.Height), SizeToContent = SizeToContent.Height, CanResize = false, WindowDecorations = WindowDecorations.None, Background = Brushes.Transparent, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
                dialog.Closing += Closing;
                dialog.AddHandler(InputElement.KeyDownEvent, ModalKeys, RoutingStrategies.Tunnel);
                dialogTask = dialog.ShowDialog(owner);
            }
            using var externalRegistration = externalToken.Register(() => Dispatcher.UIThread.Post(() =>
            {
                if (alive) state.MarkCancelling();
            }));
            var progress = new Progress<ProgressUpdate>(update => { if (alive) state.Apply(update); });
             
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Task.Run(() => operation(progress, cancellation.Token), CancellationToken.None);
        }
        finally
        {
            alive = false;
            try
            {
                owner.Closed -= OwnerClosed;
                if (host != null)
                {
                    owner.RemoveHandler(InputElement.KeyDownEvent, BlockKeys);
                    host.IsVisible = false; host.Content = null;
                    foreach (var item in disabled) item.Control.SetCurrentValue(InputElement.IsEnabledProperty, item.WasEnabled);
                }
                if (dialog != null)
                {
                    finishing = true;
                    dialog.Closing -= Closing;
                    dialog.RemoveHandler(InputElement.KeyDownEvent, ModalKeys);
                    if (dialog.IsVisible) dialog.Close();
                    if (dialogTask != null) await dialogTask;
                }
                PendingFocusRestore.Restore(owner, previousFocus);
            }
            finally
            {
                ActiveOwners.Remove(owner);
            }
        }
    }
}
