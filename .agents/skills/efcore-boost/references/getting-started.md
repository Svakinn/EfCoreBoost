# Package and application preflight

1. Find the persistence, startup and migration projects. Read their `TargetFramework` or `TargetFrameworks`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, and conditional references. Confirm the selected target for multi-targeted projects.
2. Determine resolved versions from `obj/project.assets.json`, a lock file, or `dotnet list <project> package --include-transitive` when a restore is available. Check `EfCore.Boost`, EF Core runtime and Design, and the provider. Use installed XML docs and assembly metadata to confirm signatures that vary by release. A project reference or the template's package version does not imply the same API as a newer runtime release.
3. Identify the provider and relevant server options, default schema or prefix, how DbContexts and UoWs are created, and the deployed migration history. Read the nearest working entity and call site. Continue with the [context setup](context-and-di.md) or appropriate feature reference.

## Framework lines

EfCore.Boost maintains .NET 8, 9 and 10 package lines. New features normally land on .NET 10. The following dependency families are confirmed from the indicated package metadata. Use the consuming app's resolved versions for any change.

| Package inspected | EF Core family | MySQL EF provider | PostgreSQL EF provider |
| --- | --- | --- | --- |
| 8.0.6 | EF Core 8 | Pomelo 8 | Npgsql 8 |
| 9.0.6 | EF Core 9 | Pomelo 9 | Npgsql 9 |
| 10.0.5, 10.0.6, 10.0.7 | EF Core 10 | Microting 10 | Npgsql 10 |

SQL Server uses Microsoft.EntityFrameworkCore.SqlServer. The 10.0.7 package examined documents `IConnectionAwareUowFactory<TContext>`. The corresponding 10.0.5, 10.0.6, 8.0.6 and 9.0.6 package documentation does not expose that interface. Confirm support before depending on connection reuse or exact save-and-reset behavior. Treat the Fluent parity, Azure callback, MySQL replay and migration CLI behavior in the feature references as version-sensitive. In particular, the Simple and Simple.Solution templates can embed a different Boost version from the installed template package itself.

Install `EfCore.Boost` in the Model or persistence project that uses it. Match `Microsoft.EntityFrameworkCore.Design` and the local `dotnet-ef` tool to the application's EF Core line when using migrations. Inspect the Boost package for its design-time assembly before using the Boost design factory. Configure database access through the application's configuration and secret sources.

## Verified mapping differences

Offline models built from the 10.0.5, 10.0.6 and 10.0.7 package assemblies with EF Core 10.0.16 showed these results for SQL Server, PostgreSQL and MySQL:

- A Fluent-only `HasDbGuid()` added no SQL default. The conventions replaced an earlier Fluent `HasDbSchema(...)` with the context's schema and the CLR table name. MySQL used the context's prefix. Prefer `[DbGuid]` for a database default and `[DbSchema]` for an explicit mapping with these package versions.
- `HasViewKey(...).ToView(...)` kept the explicit view name but also left a table mapping. Prefer `[ViewKey]` or verify that a later EF configuration removes the table mapping. Inspect the final view name and prefix on MySQL.
- When both delete attributes were applied to a dependent navigation, the relationship used `Cascade`. Use a single marker and verify the effective FK action.
