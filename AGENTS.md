# Daycord

Daycord is a local-first desktop app for task management, time planning and tracking, and reporting. Consult [project documentation](README.md#documentation) for details.

## Architecture and Compatibility

- Keep domain code, application contracts, and business services in Core. Keep Core independent of Desktop, Avalonia, and persistence implementations.
- Keep SQLite repositories, migrations, backup and recovery, and Excel export in Infrastructure. Infrastructure depends on Core.
- Keep presentation, navigation, localization, lifecycle, and dependency injection in Desktop. Desktop depends on Core and Infrastructure and uses application contracts for data access.
- Preserve existing behavior and compatibility with released data, settings, and workflows unless the task explicitly changes them. Obtain approval before broadening scope or refactoring.
- Preserve support for Windows x64 and macOS ARM64. Use existing platform abstractions and verify affected paths, filesystem behavior, window interactions, and keyboard behavior on the applicable targets.

## SQLite and User Data

- Use existing persistence and recovery services. Preserve migration history, transaction boundaries, integrity checks, and SQLite sidecar handling.
- Leave published migrations intact. Add a sequential migration for schema changes and verify the upgrade on an isolated copy of a supported older database.
- Use isolated test data. Never reset or mutate a real user database for testing. Keep user data, credentials, local configuration, and recovery artifacts out of Git, logs shared with others, and project memories.

## Git, Verification, and Delivery

- Check the current branch, HEAD, and working tree before editing. Preserve unrelated work. Commit, push, or merge only with explicit authorization.
- Choose checks for the affected behavior using [testing guidance](docs/testing.md). Run `git diff --check` and inspect the final file list, including new files. Run the applicable build, executable checks, and manual scenarios for functional changes. For documentation-only work, validate the artifacts directly.
- Report the changes, files, checks actually run, and remaining defects or verification limits. Hand off for review and stop at the agreed scope.

## Context Efficiency

- Use the shortest reliable path to context. Inspect known files and symbols directly. Use Rider semantic tools when available and clearly useful, and prefer targeted text search for AXAML, SQL, and XML.
- For context recovery, use [the project knowledge index](docs/ai/README.md) and read only relevant notes. Simple tasks need no context recovery.
- Reuse verified findings. Repeat searches with another tool only for a concrete reason, and reload files only when needed. Bound tool output and call hierarchy depth.
- Keep reports concise and preserve correctness and verification quality.

## YouTrack Integration

- Use the daycord-youtrack Skill for YouTrack operations.
- Retrieve issue requirements through YouTrack MCP when
  an issue ID is provided.
- All agent-authored YouTrack content must be written
  in clear, professional Russian.
- Create or update issues and articles, and publish comments,
  only within the user's authorized scope.
- Never delete YouTrack content or change access permissions.
- Preserve private tracker data and repository security rules.
