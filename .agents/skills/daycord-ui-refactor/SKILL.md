---
name: daycord-ui-refactor
description: Diagnose and make scoped Daycord Avalonia UI changes involving AXAML, styles, themes, resource dictionaries, shared controls, animations, localization, visual defects, or style centralization.
---

# Daycord UI Refactor

1. Identify the affected views, expected behavior, and authorized scope. Follow root AGENTS.md for refactoring boundaries.
2. Start with App.axaml and the affected view to trace resource includes and scope. Consult [UI conventions](../../../docs/ai/conventions.md) if you need component entry points.
3. Check current usages by resource key, selector, class, and relevant bindings. Trace `DynamicResource` through theme dictionaries and include precedence. Inspect selector specificity, pseudoclasses, and template scope. Resolve generated CommunityToolkit.Mvvm command names from their source methods and check compiled bindings against `x:DataType` and the actual data context, including templates.
4. Make the smallest change that meets the task. Share a style only when consumers have the same semantic role and should evolve together. Keep screen-specific lookalikes local.
5. Preserve existing visual and interaction behavior outside the requested change. Keep focus, selection, unsaved edits, and navigation context when changing themes or language.
6. Run the affected screens in light and dark themes. Verify resource updates while switching themes and check System mode when relevant. If the change touches theme resources or appearance settings, restart the app and verify that it restores the selected theme.
7. Verify English and Russian, including live switching and text clipping. Add or update paired keys in `Strings.resx` and `Strings.ru.resx` when changing localized text.
8. Exercise affected animations, layout at available window sizes, control states, focus, keyboard interaction, and navigation.
9. Run the Debug build from `docs/testing.md` to catch AXAML and binding compilation errors.
10. Report the themes, locales, platforms, and scenarios actually exercised. Record unavailable manual checks and their reasons. Claim visual verification only for scenarios observed in a running UI.
