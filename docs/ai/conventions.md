# UI conventions

- At startup, [App.ApplyStartupPreferences](../../src/Daycord.Desktop/App.axaml.cs) applies loaded `AppSettings.Theme` to `RequestedThemeVariant` before the main window opens.
- [SettingsView](../../src/Daycord.Desktop/Views/SettingsView.axaml) binds `SelectedTheme`. [SettingsViewModel](../../src/Daycord.Desktop/ViewModels/SettingsViewModel.cs) persists via `SaveSelectionsAsync` and `IAppSettingsService` before `ApplyAppearanceAndLanguage` sets `Application.Current.RequestedThemeVariant`. System uses `ThemeVariant.Default`.
- [App.axaml](../../src/Daycord.Desktop/App.axaml) loads `FluentTheme` and the Light and Dark dictionaries in `Themes/Palette.axaml`. [MainWindow](../../src/Daycord.Desktop/Views/MainWindow.axaml) includes `Styles/Sidebar.axaml`, `Styles/OverlayEffects.axaml` and `Themes/NavigationIcons.axaml` in window scope.
- See the developer guide for [MVVM ownership](../development.md#8-mvvm-and-ui-development), [paired EN/RU resources and live localization](../development.md#12-localization), and [shared styles and animations](../development.md#13-themes-styles-and-animations).
