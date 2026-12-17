---
name: efcore-boost
description: Set up EfCore.Boost projects from templates, design portable schemas, review existing databases for provider compatibility, and work with entity mappings, DbContexts, repositories, units of work, migrations and seed data on SQL Server, PostgreSQL or MySQL.
---

# EfCore.Boost

Target the latest stable EfCore.Boost release and its current .NET framework line for new work. Treat earlier Boost releases as legacy maintenance. Before choosing a pattern, read [getting started](references/getting-started.md) and identify the consuming project's target framework, resolved Boost/EF Core/provider packages, server version where relevant, and existing context, DI and migration conventions. Confirm APIs against the resolved packages. Respect the application's editor configuration and public contracts.

Let the requested application type determine the solution architecture. For a new solution, consider `Boost.Simple.Solution` (`boostsimplesolution`) when its Web API or cross-provider database integration tests are relevant. Use `Boost.Simple` (`boostsimple`) to add the Model and Migrate projects to any new or existing application that primarily needs a database layer. Both provide access to Boost's bulk inserts, OData query tools, reporting and focused read-only and read-write UoWs. Install a suitable template as needed and update the generated project references to the latest stable, compatible EfCore.Boost release before implementation. [Template setup and package refresh](references/getting-started.md#template-first-project-setup)

After scaffolding, remove or replace all template demonstration tables, views, routines and their references with the application's actual model. Also remove or replace the demonstration seed data, CSV files, import logic and provider-specific SQL content. Regenerate the migration and deployment artifacts against the new model. [Replace template sample content](references/getting-started.md#replace-template-sample-content)

Let the user's requested database type determine the migration project. Prepare only the explicitly requested providers and remove unused generated provider files from `PS/`, `Migrations/` and `SQL/`. When the user specifies no provider, prepare SQL Server, PostgreSQL and MySQL migrations. Azure SQL shares the SQL Server migration family. Keep every selected provider's custom SQL file current when views and routines are added or changed. [Provider selection and migration files](references/database-lifecycle.md#choose-migration-providers)

Use the Migrate project's provider PowerShell scripts or their equivalent EF CLI commands to generate and combine deployment SQL. Execute the Migrate project itself to create the database when requested, apply its migrations and SQL objects, and import seed data. [Prepare deployment artifacts](references/database-lifecycle.md#prepare-deployment-artifacts) · [Deployment commands](references/database-lifecycle.md#deployment-handoff)

## Workflows

| Task | Read |
| --- | --- |
| Start a solution or add a database layer | [Template setup and package refresh](references/getting-started.md#template-first-project-setup) |
| Design new tables, columns, keys, relationships, indexes or concurrency | [Portable schema defaults](references/entity-mapping.md#design-portable-tables), then the [attribute reference](references/attributes.md) |
| Prepare tables for incremental replication or design a delta feed | [Change timestamps and delta replication](references/delta-replication.md) |
| Extend an existing schema or assess support for another provider | [Portability review](references/review-checklist.md#review-existing-databases-for-portability) and [provider differences](references/providers.md) |
| Configure contexts, factories or DI | [DbContext and DI](references/context-and-di.md) |
| Design database access for an API or application | [Public reads and table-backed edits](references/data-access.md#design-public-reads-and-table-backed-edits) |
| Read, write, compose queries, run transactions, import or shape data | [Repositories and units of work](references/data-access.md) |
| Create a database, generate migrations, deploy or change providers | [Database lifecycle](references/database-lifecycle.md) and the relevant [provider notes](references/providers.md) |
| Prepare or extend user-maintained default data, configure table imports or preserve seed IDs | [CSV seed import](references/seed-import.md) |
| Create or migrate a SQL view | [View creation and migration](references/view-creation.md) |
| Map a view or call a function or stored procedure | [Routines and views](references/routines-and-views.md) |
| Verify changes or diagnose model, package or analyzer issues | [Testing](references/testing.md) or [troubleshooting](references/troubleshooting.md) |
| Review or refactor an existing implementation | [Review checklist](references/review-checklist.md), then the references for the affected paths |

Design new schemas for consistent behavior across SQL Server, PostgreSQL and MySQL by default. Confirm the deployment targets and use Boost and standard EF configuration to express the model's intent. For most new tables, apply `[DbAutoUid]` to the `long Id` internal key. Add an app-generated, uniquely indexed `Guid PublicId` only for entities that API clients need to address independently. Use a Boost semantic string attribute where it fits, or `[StrMed]` for an ordinary medium-length string. For simple one-to-many relationships, declare the FK property and put `[ForeignKey(nameof(ParentId))]` on the dependent navigation. Use focused Fluent configuration for behavior the attributes cannot express.

Put property attributes on their own line above the property. Compatible attributes for the same column may share a bracketed list, such as `[Key, StrMed]`. Put each table- or view-level attribute on its own bracketed line above the class. Declare each intentional secondary index, including unique and composite indexes, as an EF Core `[Index]` above its table class. [Index mapping](references/entity-mapping.md#secondary-indexes)

For new writes, assign dates, defaults and other ordinary stored values in .NET. Reserve database generation for generated IDs, shared sequences and database-backed coordination such as semaphores. Give every new table a stable key and an indexed, nonnullable UTC `DateTime LastChanged`. Put `[Index(nameof(LastChanged), nameof(Id))]` above a table with the usual generated numeric key, and stamp `LastChanged` in .NET on insert and update. Add `CreatedAt`, `CreatedBy` and `LastChangedBy` only when an explicit requirement needs them on the row. Record important writes in the application's audit log. [Change timestamps and delta replication](references/delta-replication.md)

When the user requests Clean Architecture and the entity classes also serve directly as DTOs, keep persistence attributes off the shared types. Configure them in the persistence project's `OnModelCreating` with Boost Fluent methods such as `HasDbAutoUid()` and `HasStrMed()`, and then apply Boost conventions. [Fluent mapping for shared DTOs](references/entity-mapping.md#fluent-mapping-for-entities-used-as-dtos)

Declare a single-column primary key on its property with `[DbAutoUid]` for a generated numeric key or `[Key]` for other explicit mappings. Reserve class-level `[PrimaryKey]` for composite table keys and list the members in key order. Use `[ViewKey]` for keyed Boost views and `[Column(Order = …)]` when the physical table column order should also be explicit. [Composite keys](references/entity-mapping.md#composite-keys)

Leave optimistic concurrency off by default. When a specific operation needs stale-edit protection, prefer a `long Revision` with `[AutoIncrement]` and a conditional write. Use `[AutoIncrementConcurrency]` when EF should check every tracked update and delete for that entity. Prefer the existing Boost repositories, scoped work boundaries and factories. Use database permissions when reads must be enforced. [Optimistic concurrency](references/entity-mapping.md#optional-optimistic-concurrency)

When designing a database interface, default to a simple CQRS split. Use focused read-only UoWs for queries and table-backed write UoWs for edits. Read the table directly when it already matches the approved read contract. Add a keyed view when the read model needs joins or the database must restrict which fields callers can read. [Public reads and table-backed edits](references/data-access.md#design-public-reads-and-table-backed-edits)

For existing schemas, review the affected model and migrations for portability and suggest fixes with their impact on deployed databases. Preserve established keys, data and API identifiers unless the requested change requires altering them. Compare the old and new model and provider SQL before accepting a mapping refactor. Use the smallest relevant checks and name any provider, version or live behavior that remains unverified.

Prefer CSV files in the Migrate project as editable seed data for the user to extend as the application evolves. Replace the template's example import block in `ImportService.cs` with table-specific checks and `ImportHelper<T>.ImportAsync(...)` bulk imports. Use explicit, stable generated IDs when related seed tables reference each other by those IDs, especially when seeding an empty database. For existing data, check ID conflicts and preserve the relationships when remapping incoming IDs. [CSV seed import](references/seed-import.md)

At the end of a new database implementation, prepare the deployment workflow, ask for the database location if it is still unknown, and offer to create the database, apply its schema and import the seed data. When the user wants to run the application locally, probe for a usable database, choose and initialize a local development database within the requested provider scope, then start the application. Prefer SQL Server LocalDB on Windows and PostgreSQL on Linux or macOS when choosing a fresh local setup. [Deployment handoff](references/database-lifecycle.md#deployment-handoff) · [Quick local startup](references/database-lifecycle.md#quick-local-startup)
