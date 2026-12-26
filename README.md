# libQBAvalonia

**English** | [日本語](README.ja.md)

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/MinMax25/libQBAvalonia/blob/main/LICENSE.txt)
[![.NET](https://img.shields.io/badge/.NET-10.0-blueviolet)](https://dotnet.microsoft.com/)
[![Avalonia UI](https://img.shields.io/badge/Avalonia%20UI-12.2.1-purple)](https://avaloniaui.net/)
[![NuGet](https://img.shields.io/nuget/v/libQBAvalonia)](https://www.nuget.org/packages/libQBAvalonia)
[![CI](https://github.com/MinMax25/libQBAvalonia/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/MinMax25/libQBAvalonia/actions/workflows/ci.yml)

A shared Avalonia desktop application library for the QB series. It provides dialog services, progress reporting, localization, settings management, and undo/redo support for Avalonia desktop applications on .NET 10.

The current version is `2.0.0`, targeting `net10.0`.

## Features

- Common message, file/folder selection, and three-button dialogs
- Modal window service using ViewModels resolved through DI
- Overlay/modal progress reporting and cancellation
- Undo/redo history and property change actions
- Localization integrating ResourceManager and external resx language packs (AXAML references using `{loc:Loc …}` and runtime language switching)
- Generic TOML settings store (corruption detection and backup)
- Avalonia UI helpers (ComboBoxHelper, FlyoutColorPicker with open/close notifications, DataGrid item counts and interaction behaviors, context menu behaviors, and value converters)
- Attribute metadata expressing DI registration intent

Startup, DI container construction and attribute scanning, navigation, and application-specific settings models are not included. Implement these in the consuming application.

## Requirements and scope

| Item | Details |
|---|---|
| Target Framework | `net10.0` |
| UI | Avalonia 12.2.1 |
| Scope | **Desktop** (Avalonia applications using `IClassicDesktopStyleApplicationLifetime`) |
| Out of scope | Mobile, browser, AOT and trimming |
| Operating systems | **Windows is the primary target**. Linux and macOS are experimental/reference support; correct operation in all environments is not guaranteed |
| Main dependencies | Avalonia 12.2.1, Avalonia.Controls.DataGrid 12.1.2, Avalonia.Controls.ColorPicker 12.2.1, Xaml.Behaviors.Avalonia 12.2.0, CommunityToolkit.Mvvm 8.4.2, Tomlyn 2.11.1 |

## Installation

```sh
dotnet add package libQBAvalonia --version 2.0.0
```

Or add to the project file:

```xml
<PackageReference Include="libQBAvalonia" Version="2.0.0" />
```

## Minimal usage

### Dialogs

The dependency on Material.Icons has been removed. Standard dialog icons use built-in custom Geometry. For custom dialogs, specify an Avalonia Geometry in `Icon` and its color in `IconColor`. Set `Icon = null` to hide the icon. For migration from 1.x and earlier previews, see the [dialog icon migration guide](docs/DialogIconMigration.md).

Register the service with the DI container:

```csharp
using libQBAvalonia.DialogServices;
using Microsoft.Extensions.DependencyInjection;

services.AddSingleton<IDialogService, DialogService>();

// Use in a ViewModel, for example
bool? answer = await dialog.ShowConfirmAsync("Save changes?");
if (answer == true)
{
    // Yes was selected
}

// Null if canceled or the dialog could not be displayed
string? path = await dialog.ShowOpenFileDialog("Open", "Text (*.txt)|*.txt");
```

Dialogs use the desktop lifetime's MainWindow as owner. If no MainWindow exists, nothing is displayed and a cancellation-equivalent value is returned without throwing.

### Localization

At application startup, register the consuming application's Resources class ResourceManager and specify the external language pack directory.

```csharp
using libQBAvalonia.Localization;

LocalizationManager.Instance.RegisterResourceManager("MyApp.Resources", MyApp.Resources.ResourceManager);
LocalizationManager.Instance.Initialize(Path.Combine(AppContext.BaseDirectory, "Languages"));
LocalizationManager.Instance.SetCulture("ja-JP");
```

In AXAML, use the `group-name.key-name` format.

```xml
<Window xmlns:loc="using:libQBAvalonia.Localization">
    <TextBlock Text="{loc:Loc MyApp.Resources.Title_Main}" />
</Window>
```

`LocalizationManager` is not thread-safe. Register and initialize on the UI thread at startup and call `SetCulture` on the UI thread.

### Settings store

```csharp
using libQBAvalonia.Settings;

public sealed class AppSettings
{
    public string ThemeColor { get; set; } = "Steel";
}

var store = new TomlSettingStore<AppSettings>(Path.Combine(settingsDirectory, "Setting.toml"));

SettingLoadResult<AppSettings> result = store.Load();
// result.Status is Loaded / FileNotFound / Invalid. Invalid returns defaults,
// and the original file is backed up to result.BackupPath.
AppSettings settings = result.Settings;

store.Save(settings);
```

The consuming application is responsible for the storage location and deciding whether to continue or stop startup when corruption is detected.

## Documentation

| Document | Contents |
|---|---|
| [docs/Controls.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Controls.md) | Common UI style registration, AXAML examples and public contracts |
| [docs/Overview.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Overview.md) | Supported environments, features and division of responsibilities |
| [docs/Architecture.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Architecture.md) | Architecture, UI services, UndoRedo, UI helpers and persistence |
| [docs/ClassReference.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/ClassReference.md) | Public types, API reference and service contracts |
| [docs/Localization.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Localization.md) | LocalizationManager, key resolution, runtime switching, external language pack validation and RESX format |
| [docs/Settings.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Settings.md) | ISettingStore<T> / TomlSettingStore<T>, load result classification, backup, save and exceptions |
| [docs/TestingGuide.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/TestingGuide.md) | Test responsibilities, three-OS CI results and guarantee scope, consuming application headless testing guidelines |
| [ProgressServices/README.md](https://github.com/MinMax25/libQBAvalonia/blob/main/ProgressServices/README.md) | Overlay/modal progress usage |

## Support scope and known limitations

- Desktop only; mobile and browser are out of scope. AOT and trimming are unsupported.
- `LocalizationManager` and `DialogTextProvider` are intended to be configured at startup and not modified thereafter. They are not thread-safe.
- `DialogService` returns a cancellation-equivalent value without throwing if MainWindow is absent. `WindowService` and `ProgressDialogService` throw if no owner is available. See [ClassReference](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/ClassReference.md) for contracts.
- Verification status: **Previous CI configuration:** GitHub Actions CI #8 (commit `223e75f`, Avalonia 12.2.0) ran Debug/Release builds and unit/headless tests (without displaying windows) on Windows x64 (`windows-2025`), Linux x64 (`ubuntu-24.04`), and macOS ARM64 (`macos-15`), with 181/181 passing in each configuration (0 skipped, 0 warnings). **CI for the current Avalonia 12.2.1 configuration has not been run**; local Windows Debug/Release runs passed 186/186 (0 warnings). Actual GUI verification scope is documented in release notes. **Linux GUI verification is limited to launching the consuming template application QBTemplate on Ubuntu 24.04.5 LTS (x86_64, VMware VM, GNOME/Wayland, `ja_JP.UTF-8`) and checking basic operations; other environments remain unverified. macOS has not been tested on an actual machine.** Successful CI or unit/headless tests do not establish actual GUI operation or guarantee all environments.
- Test responsibility boundary: the library's own tests (181 at CI #8, 186 in current local runs) verify contracts of services, controls, localization and settings stores. Application startup, DI configuration, XAML/resource resolution, real data integration and actual GUI verification are the consuming application's responsibility. See [TestingGuide](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/TestingGuide.md).

## Build and test from source

.NET 10 SDK or later is required.

```sh
dotnet restore libQBAvalonia.sln
dotnet build libQBAvalonia.sln -c Release
dotnet test --solution libQBAvalonia.sln -c Release
```

Tests use xUnit v3 and Microsoft.Testing.Platform (`global.json` specifies the `dotnet test` runner).

## License

MIT License. See [LICENSE.txt](https://github.com/MinMax25/libQBAvalonia/blob/main/LICENSE.txt).

Copyright (c) 2025 Min Max
