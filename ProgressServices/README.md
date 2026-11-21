# Progress dialog service

Register `IProgressDialogService` as a singleton, for example with Microsoft DI:

```csharp
services.AddSingleton<IProgressDialogService, ProgressDialogService>();
```

For overlay presentation add a `ProgressOverlayHost` as the last child of the owner window's root panel, spanning all rows and columns. The service disables its sibling controls while the overlay is visible and restores their previous enabled state and focus afterward. Modal presentation uses an owned window and does not require a host. Use a visible owner in both cases.

```csharp
try
{
    await progressService.RunAsync(owner, new ProgressOptions
    {
        Presentation = ProgressPresentation.Overlay,
        Title = "Loading data",
        Message = "Processing files…",
        CanCancel = true
    }, async (progress, token) =>
    {
        for (var i = 1; i <= 10; i++)
        {
            await Task.Delay(200, token);
            progress.Report(new ProgressUpdate(i * 10, SubMessage: $"{i}/10"));
        }
    });
}
catch (OperationCanceledException)
{
    // The operation observed cancellation and completed its cleanup.
}
```

The delegate runs on the thread pool; marshal any UI access explicitly. Reports are delivered to the UI thread. Set `IsIndeterminate` to show the spinner instead of the percentage. Optional `CancelButtonText` and `CancellingText` can be localized by the host. Cancellation is cooperative: requesting it does not finish the operation, and the service waits for the delegate to return or throw before cleaning up. Exceptions propagate after cleanup. A second operation for the same owner throws `InvalidOperationException`; different owners can run independently. Closing the owner requests cancellation. Callers must ensure the operation observes the token and completes even after its owner closes.

Modal presentation is borderless and has no title-bar close button. Escape requests cancellation only when cancellation is enabled, and the dialog remains visible until the operation finishes. A cancellation request does not itself determine the result: the delegate can complete normally or throw an exception. External cancellation also updates the cancelling message.
