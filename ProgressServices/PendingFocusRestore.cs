using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace libQBAvalonia.ProgressServices;

// 進捗の終了時点で復元先が無効な場合に、有効になった時点で一度だけフォーカスを戻す。
// 呼び出し元の非同期コマンドは、RunAsyncが戻るまで開始ボタンを無効にしているため。
// 待機時間や再試行は使わず、利用者の操作、復元先の取り外し、ownerの終了で中止して購読を解除する。UIスレッド専用
internal sealed class PendingFocusRestore
{
    private static readonly Dictionary<Window, PendingFocusRestore> Pending = new();

    private readonly Window owner;
    private readonly InputElement target;

    private PendingFocusRestore(Window owner, InputElement target)
    {
        this.owner = owner;
        this.target = target;
    }

    internal static bool IsPending(Window owner) => Pending.ContainsKey(owner);

    internal static void Restore(Window owner, InputElement? target)
    {
        Take(owner);
        if (target == null || !owner.IsVisible || !ReferenceEquals(TopLevel.GetTopLevel(target), owner)) return;
        if (target.IsEffectivelyEnabled)
        {
            target.Focus();
            return;
        }
        var pending = new PendingFocusRestore(owner, target);
        Pending.Add(owner, pending);
        pending.Subscribe();
    }

    // 待機中の復元を中止し、復元先を返す
    internal static InputElement? Take(Window owner)
    {
        if (!Pending.TryGetValue(owner, out var pending)) return null;
        pending.Cancel();
        return pending.target;
    }

    private void Subscribe()
    {
        target.PropertyChanged += OnTargetPropertyChanged;
        target.DetachedFromVisualTree += OnTargetDetached;
        owner.Closed += OnOwnerClosed;
        owner.AddHandler(InputElement.GotFocusEvent, OnUserAction, RoutingStrategies.Bubble, handledEventsToo: true);
        owner.AddHandler(InputElement.PointerPressedEvent, OnUserAction, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void Cancel()
    {
        target.PropertyChanged -= OnTargetPropertyChanged;
        target.DetachedFromVisualTree -= OnTargetDetached;
        owner.Closed -= OnOwnerClosed;
        owner.RemoveHandler(InputElement.GotFocusEvent, OnUserAction);
        owner.RemoveHandler(InputElement.PointerPressedEvent, OnUserAction);
        Pending.Remove(owner);
    }

    private void OnTargetPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property != InputElement.IsEffectivelyEnabledProperty || !target.IsEffectivelyEnabled) return;
        Cancel();
        // 別のウィンドウを操作中、または別のコントロールがフォーカスを持つ場合は奪わない
        if (!owner.IsVisible || !owner.IsActive) return;
        var focused = owner.FocusManager?.GetFocusedElement();
        if (focused is Visual visual && !ReferenceEquals(visual, owner) && visual is not ProgressOverlayHost && visual.IsAttachedToVisualTree() && visual.IsEffectivelyVisible) return;
        target.Focus();
    }

    private void OnTargetDetached(object? sender, VisualTreeAttachmentEventArgs args) => Cancel();

    private void OnOwnerClosed(object? sender, EventArgs args) => Cancel();

    private void OnUserAction(object? sender, RoutedEventArgs args) => Cancel();
}
