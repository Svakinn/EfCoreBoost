# Package and application preflight

Prefer the latest stable EfCore.Boost release for new implementations, within the application's stated compatibility requirements. For existing projects, respect package pins, follow the application's upgrade process and confirm installed APIs when an upgrade is outside the requested scope.

1. Find the persistence, startup and migration projects. Read their `TargetFramework` or `TargetFrameworks`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, and conditional references. Confirm the selected target for multi-targeted projects.
2. Determine resolved versions from `obj/project.assets.json`, a lock file, or `dotnet list <project> package --include-transitive` when a restore is available. Check `EfCore.Boost`, EF Core runtime and Design, and the provider. Use the resolved package's XML documentation and assembly metadata to confirm APIs.
3. Identify the provider and relevant server options, default schema or prefix, the table and view context boundaries, named connections, how UoWs are created, and the deployed migration history. Read the nearest working entity and call site. Continue with the [context setup](context-and-di.md) or appropriate feature reference.

## Template-first project setup

Prefer the published Boost templates as the starting point for new database projects when their architecture fits. They provide the model, UoW, design-time context factory, provider migration scripts, deployment runner and seed import examples. Let the user's application requirements determine its architecture, hosting model and UI technology. If an existing structure or a different migration workflow is preferred, integrate Boost manually or reuse only the relevant template components.

| Scenario | NuGet template package | CLI short name |
| --- | --- | --- |
| New solution where a Web API or cross-provider integration tests are useful | `EfCore.Boost.Template.Simple.Solution` | `boostsimplesolution` |
| New or existing application needing a database layer | `EfCore.Boost.Template.Simple` | `boostsimple` |

1. Check the application's target framework and SDK. Use `dotnet new list boost` to check installed templates. Install the appropriate compatible template version if it is missing or unsuitable. Use a published stable version for the target framework. Check `dotnet new <short-name> --help` for the actual template options.
2. Consider the Solution template when starting a new application that benefits from an ASP.NET Core Web API or database integration tests using Testcontainers for SQL Server, PostgreSQL and MySQL. Its Model, Migrate, API and test projects are a convenient starting point. Include the application projects and test infrastructure that support the requested solution.
3. For a desktop application, server-rendered web application, worker, CLI or other solution that primarily needs database access, create the application structure appropriate for that task and use the Simple template as the database layer. Generate it into a new directory, add its Model and Migrate projects to the solution, and add a reference to Model from the consuming application. Migrate references Model and owns design-time migration tooling, SQL deployment and seed imports. Keep ordinary application startup independent of the migration executable. When the solution already has a persistence project, generate the template in a separate directory and integrate its migration project and relevant model infrastructure while preserving the existing entity model, application interfaces and migration history.
4. After generation, remove or replace all [template sample content](#replace-template-sample-content) with the application's actual models, seed data and SQL. Select the [migration providers](database-lifecycle.md#choose-migration-providers) from the user's requirements, remove unused generated provider files, and follow the [database lifecycle](database-lifecycle.md).

The Simple template supplies the same core Boost data-access capabilities. Use `BulkInsertAsync` for efficient batch inserts, OData query composition and shaping where relevant, and keyed views and read models for reporting. Encapsulate and extend access through focused read-only `DbReadUow` and read-write `DbUow` classes, exposing only the repositories each feature needs. Use database roles where read-only access must be enforced by the database. [Data access](data-access.md) · [Reporting and views](routines-and-views.md#odata-and-excel-reporting)

For example, to create a new Catalog solution with a Web API and database integration tests or add a Catalog database layer to an application solution, use the corresponding commands below. Replace `<template-version>` with the selected version and choose an empty output directory. The `Context` and `Schema` parameters are supported by the .NET 10 templates examined. Confirm them for the selected version.

```text
dotnet new install EfCore.Boost.Template.Simple.Solution::<template-version>
dotnet new boostsimplesolution -n Catalog --Context CatalogContext --Schema catalog -o ./Catalog
```

```text
dotnet new install EfCore.Boost.Template.Simple::<template-version>
dotnet new boostsimple -n Catalog --Context CatalogContext --Schema catalog -o ./Database
dotnet sln <existing-solution> add ./Database/Catalog.Model/Catalog.Model.csproj ./Database/Catalog.Migrate/Catalog.Migrate.csproj
dotnet add <app-project> reference ./Database/Catalog.Model/Catalog.Model.csproj
```

### Replace template sample content

The generated examples show how the infrastructure works. Replace them as part of scaffolding the actual database layer in both templates. For example, the Simple templates include the `IpInfo` table, `IpInfoView`, routines, sample seed rows and provider-specific SQL.

- **Model project.** Remove or replace the example table and view classes, their `DbSet` registrations, mappings, model seed rows, repository getters and stored routine methods. For an application with tables and views, prefer adapting the generated context into a table context and adding a separate view context. Apply Boost conventions to both and point their named connections to the same database. Keep model-managed seed data and write/table-backed read UoWs on the table context, with focused view read UoWs on the view context. If the developer chooses a combined context, retain it and adapt its mappings and repositories. Update sample API and integration tests as applicable. [Context architecture](context-and-di.md#table-and-view-contexts)
- **Migrate seed data.** Remove the sample `IpInfo` import block in `ImportService.cs` and remove or replace its CSV file under `CSV/`. Adapt the table-specific imports, entity mappings and project file copy entries to the actual data files. Reuse the generic `ImportHelper<T>` infrastructure and follow the [CSV seed import workflow](seed-import.md).
- **Migrate SQL.** Remove demonstration views, routines, indexes, data and other sample definitions from every provider's custom SQL files under `SQL/`, including any numbered migration SQL files. Add the application's own provider-specific SQL where required. For unused custom SQL files expected by the generation scripts, keep an empty file or a comment. Adapt the database provisioning scripts and configuration to the application's schema and deployment requirements.
- **Migration artifacts.** Discard sample-only migrations, snapshots and pre-generated `Migrations/DbDeploy_*` scripts from the fresh scaffold. Point the design-time factory, the `--context` arguments and script migration/snapshot paths to the table context. Generate new baselines and deployment SQL for the table model and active providers, appending the matching provider view definitions after their table dependencies. Preserve the application’s existing migration history when integrating into an established database layer.

Search the generated projects and deployment scripts for remaining references to removed sample objects, such as `IpInfo`. Build the resulting solution and inspect the generated SQL and seed files before deployment. The finished schema and seed import should contain only data and objects required by the application.

### Refresh generated package references

The templates can lag behind the runtime packages. After scaffolding, prefer the latest stable EfCore.Boost release compatible with the selected target framework and the application's package version requirements. Resolve it from the configured package feeds and update the generated Model project's reference as appropriate. Follow the application's central package management and version policies where present. Check every generated Boost reference for consistency.

For a project with a direct package reference, use the following commands to inspect available updates and update Boost. Substitute the actual project path and selected package version.

```text
dotnet list <model-project> package --outdated
dotnet add <model-project> package EfCore.Boost --version <latest-compatible-stable-version>
```

Align generated EF Core Design references and the local `dotnet-ef` tool with the resolved EF Core version. Restore, inspect the resulting dependencies and build the solution.

```text
dotnet restore <solution>
dotnet list <solution> package --outdated --include-transitive
dotnet list <solution> package --vulnerable --include-transitive
dotnet build <solution> --no-restore
```

Check that the direct and transitive provider packages resolve to compatible versions and address reported vulnerabilities or stale dependencies where compatible updates are available. Report unresolved findings or unavailable package audits. Confirm the generated code and migration tooling still work against the updated packages. Follow the application's upgrade process for already deployed Boost projects.

## Current framework and providers

The current Boost development line targets .NET 10 and EF Core 10. For new projects, select a Boost package and framework compatible with the developer's target, preferring the current stable line when the choice is open. Use its resolved provider dependencies. The current provider packages are `Microsoft.EntityFrameworkCore.SqlServer`, `Npgsql.EntityFrameworkCore.PostgreSQL` and `Microting.EntityFrameworkCore.MySql`. Check the actual target framework and package metadata when a new release is available.

Install `EfCore.Boost` in the Model or persistence project that uses it. Match `Microsoft.EntityFrameworkCore.Design` and the local `dotnet-ef` tool to the application's resolved EF Core version when using migrations. Inspect the Boost package for its design-time assembly before using the Boost design factory. Configure database access through the application's configuration and secret sources. Follow the [entity mapping](entity-mapping.md) and [verification](testing.md) guidance for attribute and Fluent configurations.
