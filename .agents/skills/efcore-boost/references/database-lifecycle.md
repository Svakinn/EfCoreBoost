# Database creation, migrations and deployment

Start by identifying the active provider or providers, target database, last deployed migration, separate SQL objects and seed requirements. Keep database provisioning, schema deployment and data transfer distinct.

## Fresh database

When designing a new model, start with the [portable mapping defaults](entity-mapping.md#design-portable-tables) and review a baseline for each intended provider. When provisioning a fresh database from an established model, use that provider's existing baseline.

1. Use the project's provisioning workflow to create the database with the correct encoding/collation, roles and extensions. Boost template workflows use provider create SQL and `ExecuteAdminDbSqlScriptAsync` when the UoW is config-backed. Its admin context targets SQL Server `master`, PostgreSQL `postgres`, or the configured MySQL server without the application database name. Use only the authorized admin identity and target. Check Azure provisioning separately.
2. Apply the provider's reviewed baseline migration script and any required views, procedures or functions. Use the app's deployment tool or Boost's `ExecSqlScriptAsync` for vetted scripts. The default is execution without an added outer transaction. Choose transaction handling based on the script's existing transactions and the engine's DDL semantics.
3. Seed small static lookup rows through migrations if they belong to the schema release. Use a separate seed or import operation for operational datasets. Verify the resulting schema and routine/view definitions in a disposable environment.

Using EF `EnsureCreatedAsync` is appropriate for a disposable, migrations-free model test. It cannot establish an EF migration history for incremental deployments or create a mapped physical view or routine automatically.

## Design time and incremental upgrades

For a change to a deployed schema, start with the [portability review](review-checklist.md#review-existing-databases-for-portability). Use the deployed migration as the starting point for each active provider and account for existing data, keys and API identifiers.

- For views, build DDL against the effective provider model and include it in the project's [view migration workflow](view-creation.md#put-the-view-in-the-migration-workflow).
- Inspect the startup and migrations projects, their EF Design dependency, the `dotnet-ef` version and the application's history table. The Boost design assembly may ship inside `EfCore.Boost`. Where it does, a concrete `EfCore.Boost.Design.DesignDbContextFactoryBase<TContext>` overrides `CreateContext(IConfigurationRoot configuration, string connName)` and can return `SecureContextFactory.CreateDbContextForMigrations<TContext, TFactory>(configuration, connName)`. The helper uses the concrete factory's assembly for migrations. Use the working directory, settings filename and environment for the installed version. Pass `-- --connName <name>` when the concrete factory supports it.
- Generate against the actual target provider and that provider's snapshot. For a new schema change, use the app's established `dotnet ef migrations add` flow. For deployment, generate SQL from the deployed migration to the intended target. Review both the C# migration and provider SQL. Preserve existing histories and avoid generating from the wrong provider snapshot.
- If supported by the project, a named context and provider connection can use a reviewed script command such as the following. Use actual project paths and migrations from the consuming app.

```text
dotnet ef migrations script <deployed-migration> <target-migration> --project <migration-project> --startup-project <startup-project> --context <context-type> --output <sql-file> -- --connName <connection-name>
```

- In generated Boost projects, inspect the actual `PS` scripts and migration runner before use. Initial `*Migrate.ps1` scripts can clear the selected provider's migration sources and switch `.cs`/`.xcs` snapshots. Incremental `*AddMigration.ps1` scripts build on an existing provider history. Use a disposable copy for experimental generation. Some released template variants have PostgreSQL `Postgres`/`PgSQL` mismatches or case-sensitive path issues. Check helper names, SQL files and configuration filenames before running on Linux. When the runner supports `migrate --script <path>`, pass the reviewed numbered artifact explicitly. Older runners can select only the baseline, so deploy an incremental artifact through a tool that explicitly accepts it.
- Review migration statements for drops, rename-as-recreate, backfills, changes in defaults or constraints, SQL object dependencies and destructive data operations. Inspect output and apply it only to the approved target. Check old-to-new history and rollback or recovery for that environment.

## One provider or several

For one actively supported provider maintain its history. For apps that must deploy simultaneously to multiple providers, maintain and test one history and SQL artifact set per active provider. A separate migrations project per provider can isolate snapshots. Adding a provider requires a clean schema deployment and behavioral checks on that engine. Moving existing business data also requires an explicit transfer, verification and cutover plan. [Provider differences](providers.md) · [Verification](testing.md)
