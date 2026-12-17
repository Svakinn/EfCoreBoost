# Database creation, migrations and deployment

Start by identifying the active provider or providers, target database, last deployed migration, separate SQL objects and seed requirements. Keep database provisioning, schema deployment and data transfer distinct. The Migrate project and script workflow described below are Boost template defaults. Follow the developer's chosen workflow, such as separate provider migration projects, direct EF CLI commands or an existing deployment pipeline, when applicable. Preserve the established provider scope and deployment history.

With the preferred two-context architecture, the table context owns EF migrations, snapshots and model-managed seed data for each provider. The view context maps read models over the same database. Keep all provider-specific view definitions in the Migrate project, alongside the table context's migration artifacts. [Context architecture](context-and-di.md#table-and-view-contexts)

## Choose migration providers

For a new database layer, follow the user's prompt and any established provider requirements. If the user specifies SQL Server, Azure SQL, PostgreSQL, MySQL or MariaDB, prepare that provider's migrations only. If several are requested, prepare exactly the requested set. When no provider preference or requirement is established, default to migrations and custom SQL for all three Boost provider families (SQL Server, PostgreSQL and MySQL), including the Azure provisioning option under SQL Server. The later choice of a local development server selects which prepared migration to execute. Preserve all existing supported providers unless the user narrows the application's database support.

### Retain provider-specific files

Remove the unwanted provider files from the generated Migrate project. Use the actual filenames and casing in the installed template. The table shows the files to retain for each requested family, including any numbered variants.

| Provider | `PS/` | `Migrations/` | `SQL/` |
| --- | --- | --- | --- |
| SQL Server / LocalDB | `MsMigrate.ps1`, `MsAddMigration.ps1` | `MsSQL/`, `DbDeploy_MsSQL*.sql` | `MsSqlCreateDb.sql`, `MsSql.sql`, `MsSQL-<n>.sql` |
| Azure SQL | Same SQL Server scripts | Same SQL Server migrations | Same SQL Server schema SQL, plus `AzureCreateDb.sql`, `AzurePrepareDb.sql` where used |
| PostgreSQL | `PgMigrate.ps1`, `PgAddMigration.ps1` | `PgSQL/`, `DbDeploy_PgSQL*.pgsql` | `PgSqlCreateDb.pgsql`, `PgSql.pgsql`, `PgSql-<n>.pgsql` |
| MySQL / MariaDB | `MyMigrate.ps1`, `MyAddMigration.ps1` | `MySQL/`, `DbDeploy_MySQL*.mysql` | `MySqlCreateDb.mysql`, `MySql.mysql`, `MySQL-<n>.mysql` |

- Keep the shared `PS/Helpers.ps1` and generic migration runner/import code. SQL Server files use `.sql`, PostgreSQL uses `.pgsql` and MySQL uses `.mysql`. Identify C# migrations and snapshots (`.cs`/`.xcs`) by their provider folder. Keep Azure-specific provisioning files when Azure is an intended target or all targets are retained. Azure SQL uses the SQL Server EF provider and SQL migration. The template runner's `createdb` command selects `MsSqlCreateDb.sql` for this provider family, so keep that file when the runner still uses it or adapt the runner for the Azure provisioning workflow.
- Remove the project file's folder and output-copy entries for the discarded generated files, and remove unused sample connection profiles. Update `DefaultAppConnName` to a retained profile when necessary. Update any test project references to the removed provider artifacts and retain the tests for the selected providers. Check that the retained scripts still use the correct case-sensitive filenames and that shared helper paths resolve.
- Generate a baseline and deployment artifact for each retained provider. Use the selected connection profile, actual or intended engine version, and matching custom SQL. Configure the PostgreSQL and MySQL server versions for offline model generation where needed. For established applications, preserve deployed migration histories and existing supported providers unless the user requests retiring them.
- Add each new or changed view and routine's definition to the corresponding retained provider's custom SQL file at the time the model changes. Include its DDL in the generated deployment script. For a deployed schema, also include the required change in the numbered migration SQL for that upgrade. [View creation](view-creation.md#put-the-view-in-the-migration-workflow)

## Prepare deployment artifacts

The Migrate project contains both the tools for generating the migration artifacts and the executable for applying them. First generate the appropriate deployment SQL for the actual model. The provider PowerShell scripts under `PS/` automate this process.

- Run `MsMigrate.ps1`, `PgMigrate.ps1` or `MyMigrate.ps1` to create a fresh baseline during initial development. These scripts clear that provider's existing migration sources and generate new migrations and SQL.
- Run the corresponding `MsAddMigration.ps1`, `PgAddMigration.ps1` or `MyAddMigration.ps1` when preparing an incremental change. These scripts preserve the selected provider's history and build a numbered deployment artifact for the new migration.
- The scripts and `Helpers.ps1` handle activating the selected provider's migration and snapshot files, disabling other provider histories through `.cs`/`.xcs` file extensions, invoking `dotnet ef migrations add` and `dotnet ef migrations script`, and merging provider-specific hand-written SQL in the required order. Set each script's `$migrations` entry and snapshot/output paths to the actual table context. Include `--context <table-context>` in every EF CLI invocation. Merge the view definitions after the underlying tables and columns exist. The resulting `Migrations/DbDeploy_*` files are the artifacts consumed by the Migrate executable.

For example, from a generated Migrate project directory, the following PowerShell command prepares the initial SQL Server deployment artifact for the named `CatalogMs` connection.

```powershell
pwsh -File ./PS/MsMigrate.ps1 -ConnName CatalogMs
```

If PowerShell execution is unavailable, read the provider script and `Helpers.ps1` where accessible and reproduce their workflow using the available shell, EF CLI and file operations. For example, after activating the intended provider history, the underlying initial-generation commands for the same SQL Server profile are similar to these from the migration project directory. Substitute the actual project, context, migration and output names.

```text
dotnet ef migrations add InitCatalogTableContext --context CatalogTableContext --project Catalog.Migrate.csproj --output-dir Migrations/MsSQL/SnapCatalogTableContext -- --connName CatalogMs
dotnet ef migrations script 0 InitCatalogTableContext --context CatalogTableContext --project Catalog.Migrate.csproj --output Migrations/MsSQL/InitCatalogTableContext.sql -- --connName CatalogMs
```

Combine the generated SQL with `SQL/MsSql.sql` in that order, retaining the SQL Server batch boundaries expected by the deployment runner, and write the complete artifact to `Migrations/DbDeploy_MsSQL.sql`. For incremental generation, use the previous and newly added migration names as the script range, and append the corresponding numbered custom SQL file. Follow the generated project's README and this documented pipeline if the PowerShell scripts themselves cannot be read. Preserve the application's migration history and use the [Migrate executable](#deployment-handoff) to apply the reviewed artifacts.

## Fresh database

When designing a new model, start with the [portable mapping defaults](entity-mapping.md#design-portable-tables) and review a baseline for each intended provider. Complete the [template sample cleanup](getting-started.md#replace-template-sample-content) before generating a new baseline. When provisioning a fresh database from an established model, use that provider's existing baseline.

Build the Migrate project to copy the prepared SQL and seed files to its output directory. Use its command-line executable for normal database deployment and select the named target connection. The [deployment commands](#deployment-handoff) handle the following steps.

1. Run the Migrate project's `createdb` (or `create`) command when the user requests creation of a new database. Ensure the create SQL and named connection profile specify the same database name, with the appropriate encoding, collation, roles and extensions. Review and adapt template collation candidates for the application's language and region before creation. Prefer case-insensitive comparisons for business databases. Internally, the command uses the provider's create SQL and `ExecuteAdminDbSqlScriptAsync` on a configuration-backed UoW. Its admin context targets SQL Server `master`, PostgreSQL `postgres`, or the MySQL server without the application database name. Use the authorized admin identity and target, and adapt the Azure provisioning path when required. [Collation selection](providers.md#string-comparison-and-collations)
2. Run the Migrate project's `migrate` command to apply the selected provider's reviewed baseline deployment script, including the table migrations followed by the SQL views and routines whose dependencies now exist. Internally the runner uses `ExecSqlScriptAsync`, which executes the script without an added outer transaction by default. Review the script's own transaction boundaries and the engine's DDL semantics.
3. Run the Migrate project's `import` command for default and operational seed data. Keep small static lookup rows in migrations when they must be part of the schema release. Use the `check` command and verify the resulting schema, required routine/view definitions and seed data. In environments with a DBA-managed deployment workflow, the generated SQL artifacts are also available for that workflow.

Using EF `EnsureCreatedAsync` on the table context is appropriate for a disposable, migrations-free model test. Deploy the physical views and routines explicitly when the test uses them. Use the table context's migration artifacts for release deployment and incremental upgrades.

## Editable seed data

Prefer user-editable, UTF-8 CSV files for application defaults, lookup values and initial business data. Keep them under `CSV/` in the Migrate project so the user can add or revise rows as the application evolves. Use one comma-delimited file per dataset, with explicit headers, stable business keys or deliberate seed IDs, and clear references between tables. Populate UTC change timestamps on imported rows and preserve stable public GUIDs when the dataset uses them. CSV files work with text editors and spreadsheet applications and are easy to review in source control. Keep the import logic and its CSV files together in the migration project.

Adapt `ImportService.cs` for the application's actual tables and reuse `ImportHelper<T>` for bulk insertion through the table context's UoW. Prefer preserving explicit auto-generated IDs during initial seeding of an empty database, especially when parent and child CSV files reference those IDs. When adding seed rows to an existing database, check for ID conflicts and ensure any remapping of incoming IDs also updates the dependent foreign keys. Choose a safe skip, abort or incremental import policy for nonempty tables. See [CSV seed import](seed-import.md) for the implementation workflow, examples and identity handling. Keep `HasData` in the table context for small, fixed rows that must be versioned with the schema.

## Design time and incremental upgrades

For a change to a deployed schema, start with the [portability review](review-checklist.md#review-existing-databases-for-portability). Use the deployed migration as the starting point for each active provider and account for existing data, keys and API identifiers.

- For views, build DDL against the effective provider model and include it in the project's [view migration workflow](view-creation.md#put-the-view-in-the-migration-workflow).
- Inspect the startup and migrations projects, their EF Design dependency, the `dotnet-ef` version and the application's history table. Register the design-time factory for the table context in the Migrate project. The Boost design assembly may ship inside `EfCore.Boost`. Where it does, a concrete `EfCore.Boost.Design.DesignDbContextFactoryBase<TContext>` overrides `CreateContext(IConfigurationRoot configuration, string connName)` and can return `SecureContextFactory.CreateDbContextForMigrations<TContext, TFactory>(configuration, connName)`. The helper uses the concrete factory's assembly for migrations. Use the working directory, settings filename and environment for the installed version. Pass `-- --connName <name>` when the concrete factory supports it.
- Generate against the table context, actual target provider and that provider's snapshot. For a new schema change, use the app's established `dotnet ef migrations add` flow with an explicit context. For deployment, generate SQL from the deployed migration to the intended target. Include view-only SQL changes in the same deployment history. Review both the C# migration and provider SQL. Preserve existing histories and avoid generating from the wrong provider snapshot.
- For an existing combined context, preserve its table migration ownership and context type where practical when moving view mappings into a separate context. Review the resulting model diff for changes to tables, constraints, seeds or unintended view/table operations. Account for existing migration metadata and snapshots before any context rename. Review SQL object dependencies and retain the previous deployed view definitions in the upgrade workflow.

For example, in `Billing.Migrate`, a design-time factory for the billing sample is:

```csharp
using Billing;
using EfCore.Boost;
using EfCore.Boost.Design;
using Microsoft.Extensions.Configuration;

public sealed class BillingTableContextFactory : DesignDbContextFactoryBase<BillingTableContext>
{
    protected override BillingTableContext CreateContext(IConfigurationRoot configuration, string connName)
        => SecureContextFactory.CreateDbContextForMigrations<BillingTableContext, BillingTableContextFactory>(configuration, connName);
}
```

Use the migration or table connection profile as appropriate to the authorized deployment and select the table context explicitly. Use actual project paths and migrations from the consuming app.

```text
dotnet ef migrations script <deployed-migration> <target-migration> --project <migration-project> --startup-project <startup-project> --context <table-context> --output <sql-file> -- --connName <migration-connection-name>
```

- In generated Boost projects, use the provider's incremental `*AddMigration.ps1` script or reproduce the [deployment artifact preparation](#prepare-deployment-artifacts) commands against the existing provider history. Use a disposable copy for experimental generation. Check helper names, SQL files and configuration filenames for correct paths and casing. Execute the Migrate project with `migrate --script <path>` to apply the reviewed numbered artifact explicitly.
- Review migration statements for drops, rename-as-recreate, backfills, changes in defaults or constraints, SQL object dependencies and destructive data operations. Inspect output and apply it only to the approved target. Check old-to-new history and rollback or recovery for that environment.

## One provider or several

For one actively supported provider maintain its history. For apps that must deploy simultaneously to multiple providers, maintain and test one history and SQL artifact set per active provider. A separate migrations project per provider can isolate snapshots. Adding a provider requires a clean schema deployment and behavioral checks on that engine. Moving existing business data also requires an explicit transfer, verification and cutover plan. [Provider differences](providers.md) · [Verification](testing.md)

## Deployment handoff

When the new database layer is ready, build the migration project, prepare the selected provider migration scripts and seed files, and verify the available commands. Report which steps have been verified. For a normal deployment, if the intended database location is still unknown, ask for the provider, server or instance, database name and connection profile. Use the application's configuration and secret sources for credentials. Offer to run the migration workflow once the user supplies the target and requests deployment. If deployment is already requested and the target is known, carry it through to verification. For a user requesting an immediate local run, use the [quick local startup](#quick-local-startup) workflow.

For a fresh target, build and execute the Migrate project using the selected connection profile. The current Simple template runner supports the following sequence. Check its `--help` and use the reviewed deployment script for the intended provider. The optional initial `check` command can verify access before database creation.

```text
dotnet run --project <migration-project> -- <connection-name> check
dotnet run --project <migration-project> -- <connection-name> createdb
dotnet run --project <migration-project> -- <connection-name> migrate --script <reviewed-sql-file>
dotnet run --project <migration-project> -- <connection-name> import
dotnet run --project <migration-project> -- <connection-name> check
```

Use `migrate` without `--script` to select the provider's standard generated baseline artifact. The `--script` option explicitly selects the reviewed artifact, including a numbered incremental script when upgrading an existing database. For an existing target, omit `createdb` and apply the relevant incremental migrations and seed updates. Verify required seed rows and relationships after import.

## Quick local startup

When the user asks to run the application locally or requests a quick working demo, proceed with a suitable local database and initialization. Reuse an established, reachable local development profile when the application already has one and it matches the requested provider scope. For a new setup, choose the OS default below within the selected provider scope. Select a project-specific development database and use the application's development settings and secret sources. Explain the selected provider and database in the handoff. Ask for missing connection details only if a usable local target cannot be established from the environment.

### Windows

Prefer SQL Server Express LocalDB when SQL Server is permitted by the application's provider scope. Check the availability and state of the automatic instance, start it if necessary, and verify a connection to its admin database. [LocalDB utility](https://learn.microsoft.com/en-us/sql/tools/sqllocaldb-utility)

```powershell
SqlLocalDB info MSSQLLocalDB
SqlLocalDB start MSSQLLocalDB
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -d master -l 5 -b -Q "SELECT 1"
```

For example, configure a local Catalog database in the application's development configuration (usually `appsettings.Development.json` or a named profile in its `appsettings.json`) and the Migrate project's corresponding configuration. Use the same database name in the connection profile and `MsSqlCreateDb.sql`.

```json
{
  "DefaultAppConnName": "LocalDev",
  "DBConnections": {
    "LocalDev": {
      "Provider": "SqlServer",
      "ConnectionString": "Server=(localdb)\\MSSQLLocalDB;Database=Catalog_Dev;Integrated Security=True;TrustServerCertificate=True"
    }
  }
}
```

If LocalDB is unavailable, use another reachable, compatible local engine within the selected provider scope. If the user explicitly requested PostgreSQL or MySQL/MariaDB, use that engine on Windows as well. An Azure SQL deployment requires its own target and authentication profile. A local SQL Server development profile can exercise the shared SQL Server schema when appropriate for the application.

### Linux and macOS

Prefer PostgreSQL for a fresh local setup when the user has no provider preference. A reachable, configured MySQL or MariaDB instance can be the quickest choice when it is already available and permitted by the application. Inspect local configuration and probe installed clients and servers using the configured host, port or socket. For common default ports, these commands give a quick availability check.

```sh
command -v pg_isready >/dev/null && pg_isready -h 127.0.0.1 -p 5432 -t 3
command -v mariadb-admin >/dev/null && mariadb-admin --protocol=tcp --host=127.0.0.1 --port=3306 --connect-timeout=3 ping
command -v mysqladmin >/dev/null && mysqladmin --protocol=tcp --host=127.0.0.1 --port=3306 --connect-timeout=3 ping
```

Check Unix socket connections as well when relevant. These checks establish server availability. Verify authorized login, access to the intended database and provisioning rights separately. [PostgreSQL readiness](https://www.postgresql.org/docs/current/app-pg-isready.html) · [MariaDB administration](https://mariadb.com/docs/server/clients-and-utilities/administrative-tools/mariadb-admin) · [MySQL administration](https://dev.mysql.com/doc/refman/en/mysqladmin.html)

If no compatible server is reachable, check `docker info` and the application's existing Docker Compose configuration. When Docker is available and the user requested a local run, use a project-specific database container with a compatible pinned engine image, local-only connectivity and development credentials. Use PostgreSQL as the default container engine, or the explicitly requested engine. Start an existing local development service if appropriate. If database software installation, elevated privileges or shared server access is required, ask for the specific prerequisite.

For MariaDB, use the MySQL migration family and set the connection provider to `MySql` or `MariaDb`. Configure `DBConnections:<name>:MySql:ServerType` as `MariaDb` and `ServerVersion` to the actual server version. Check the collation and SQL in `MySqlCreateDb.mysql` and all generated artifacts against that MariaDB version. [Provider settings](context-and-di.md#context-creation-and-configuration)

### Initialize and run

1. Choose the local development database name and connection profiles. Configure the migration tool, table context and view context for that same database. For local development both UoW types may use the same profile explicitly. Preserve any existing nondevelopment profiles.
2. Review and adapt the retained database creation SQL to the actual development database name, collation, roles and engine version. If provider-native provisioning or a container's initialization creates the database, verify that target and continue with schema deployment.
3. Generate the selected engine's migration artifacts if they are missing. Execute the [Migrate project's deployment commands](#deployment-handoff) to create the database if needed, apply the reviewed schema and view SQL, import seed data and verify the schema and required rows. Use the established incremental workflow for an existing application database.
4. Start the application against the local development profile and confirm it can read and write as required. A one-provider local run leaves migration artifacts for the other requested providers available for future deployment.
