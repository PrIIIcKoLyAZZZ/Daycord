# Persistence entry points

- [MigrationRunner](../../src/Daycord.Infrastructure/Persistence/MigrationRunner.cs) validates ordered versions, filenames and SHA-256 checksums against embedded SQL resources. Preserve published migration bytes and add a sequential migration. Unknown or newer histories have no automatic downgrade. See [migration rules](../database.md#7-schema-migrations).
- [SqliteConnectionFactory](../../src/Daycord.Infrastructure/Persistence/SqliteConnectionFactory.cs) enables foreign keys and disables connection pooling. Repositories are under `src/Daycord.Infrastructure/Persistence/Repositories`.
- Trace `PendingRestoreCoordinator`, `SqliteSnapshotValidator` and migrations together for snapshot or startup changes. See [recovery component responsibilities](../backup-and-recovery.md#9-component-responsibilities) and [cross-version verification](../testing.md#7-cross-version-upgrade-verification).
