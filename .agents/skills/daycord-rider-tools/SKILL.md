---
name: daycord-rider-tools
description: Use Rider MCP in Router-only mode for Daycord C# symbol lookup, call hierarchy, and scoped file inspections when IDE analysis adds value.
---

# Daycord Rider MCP

## Router-only invocation

Call `jetbrains_air_ide.execute_tool` with `command` set to the tool name and its arguments. Pass `projectPath` separately, using the active Daycord project root from the workspace or the current Git root. Resolve it per checkout.

Use the [official Rider MCP documentation](https://www.jetbrains.com/help/rider/mcp-server.html) for tool names and parameters. Avoid speculative names and unsupported help commands.

## Observed in Daycord

- `search_symbol --q SettingsViewModel --limit 5` located the class in `src/Daycord.Desktop/ViewModels/SettingsViewModel.cs` at line 54.
- `get_symbol_info --filePath src/Daycord.Desktop/ViewModels/SettingsViewModel.cs --line 54 --column 25` returned `{"documentation":""}` with no tool error. Read the declaration directly when documentation is empty.

## Documented capabilities

- `search_symbol` finds symbols by identifier fragment. Set `q` and start with a `limit` of 5–10.
- `get_symbol_info` requests Quick Documentation at a project-relative `filePath` and 1-based `line` and `column`.
- `analyze_calls` takes `symbolFqn`, `analysisKind` (`INCOMING_CALLS` or `OUTGOING_CALLS`), `depth`, `maxChildren`, and `maxNodes`. Start at depth 1–2 with a small per-node child limit and at most 30 total nodes. Daycord execution is unverified.
- `get_file_problems` inspects a project-relative `filePath`. Use `errorsOnly` to filter severity and `timeout` to bound the inspection in milliseconds. Daycord execution is unverified.

## Choose the shortest reliable path

- Use Rider semantics when symbol resolution, call relationships, or IDE inspections add value. Read the relevant file directly when its location is already known.
- Prefer targeted text search for AXAML, SQL, XML, and localization resources. Avoid running the same search in Rider and the terminal.
- Batch independent calls when supported. Inspect each result for useful data and signs of truncation.
- Retry with corrected arguments only when the cause is understood. Otherwise use targeted source search.
- Do not access real user databases through MCP. Run the verification appropriate to the change even when IDE inspections pass.
