---
name: efcore-boost
description: Use EfCore.Boost to design portable schemas, review existing databases for provider compatibility, and work with entity mappings, DbContexts, repositories, units of work and migrations on SQL Server, PostgreSQL or MySQL.
---

# EfCore.Boost

Before choosing a pattern, read [getting started](references/getting-started.md) and identify the consuming project's target framework, resolved Boost/EF Core/provider packages, server version where relevant, and existing context, DI and migration conventions. Confirm version-sensitive APIs against the installed packages. Respect the application's editor configuration and public contracts.

## Workflows

| Task | Read |
| --- | --- |
| Design new tables, columns, keys, relationships, indexes or concurrency | [Portable schema defaults](references/entity-mapping.md#design-portable-tables), then the [attribute reference](references/attributes.md) |
| Prepare tables for incremental replication or design a delta feed | [Change timestamps and delta replication](references/delta-replication.md) |
| Extend an existing schema or assess support for another provider | [Portability review](references/review-checklist.md#review-existing-databases-for-portability) and [provider differences](references/providers.md) |
| Configure contexts, factories or DI | [DbContext and DI](references/context-and-di.md) |
| Design database access for an API or application | [Public reads and table-backed edits](references/data-access.md#design-public-reads-and-table-backed-edits) |
| Read, write, compose queries, run transactions, import or shape data | [Repositories and units of work](references/data-access.md) |
| Create a database, generate migrations, deploy or change providers | [Database lifecycle](references/database-lifecycle.md) and the relevant [provider notes](references/providers.md) |
| Create or migrate a SQL view | [View creation and migration](references/view-creation.md) |
| Map a view or call a function or stored procedure | [Routines and views](references/routines-and-views.md) |
| Verify changes or diagnose model, package or analyzer issues | [Testing](references/testing.md) or [troubleshooting](references/troubleshooting.md) |
| Review or refactor an existing implementation | [Review checklist](references/review-checklist.md), then the references for the affected paths |

Design new schemas for consistent behavior across SQL Server, PostgreSQL and MySQL by default. Confirm the deployment targets and use Boost and standard EF configuration to express the model's intent. For most new tables, apply `[DbAutoUid]` to the `long Id` internal key. Add an app-generated, uniquely indexed `Guid PublicId` only for entities that API clients need to address independently. Use a Boost semantic string attribute where it fits, or `[StrMed]` for an ordinary medium-length string. For simple one-to-many relationships, declare the FK property and put `[ForeignKey(nameof(ParentId))]` on the dependent navigation. Use focused Fluent configuration for behavior the attributes cannot express.

Put property attributes on their own line above the property. Compatible attributes for the same column may share a bracketed list, such as `[Key, StrMed]`. Put each table- or view-level attribute on its own bracketed line above the class. [Mapping example](references/entity-mapping.md#composite-keys)

For new writes, assign dates, defaults and other ordinary stored values in .NET. Reserve database generation for generated IDs, shared sequences and database-backed coordination such as semaphores. Give every new table a stable key and an indexed, nonnullable UTC `DateTime LastChanged`. Index `(LastChanged, Id)` for the usual generated numeric key, and stamp it in .NET on insert and update. Add `CreatedAt`, `CreatedBy` and `LastChangedBy` only when an explicit requirement needs them on the row. Record important writes in the application's audit log. [Change timestamps and delta replication](references/delta-replication.md)

When the user requests Clean Architecture and the entity classes also serve directly as DTOs, keep persistence attributes off the shared types. Configure them in the persistence project's `OnModelCreating` with Boost Fluent methods such as `HasDbAutoUid()` and `HasStrMed()`, and then apply Boost conventions. [Fluent mapping for shared DTOs](references/entity-mapping.md#fluent-mapping-for-entities-used-as-dtos)

Declare composite key members in order on the entity class using `[PrimaryKey]` for a table or `[ViewKey]` for a Boost view. Use `[Column(Order = …)]` when the physical column order of a new table should also be explicit. [Composite keys](references/entity-mapping.md#composite-keys)

Leave optimistic concurrency off by default. When a specific operation needs stale-edit protection, prefer a `long Revision` with `[AutoIncrement]` and a conditional write. Use `[AutoIncrementConcurrency]` when EF should check every tracked update and delete for that entity. Prefer the existing Boost repositories, scoped work boundaries and factories. Use database permissions when reads must be enforced. [Optimistic concurrency](references/entity-mapping.md#optional-optimistic-concurrency)

When designing a database interface, default to a simple CQRS split. Use focused read-only UoWs for queries and table-backed write UoWs for edits. Read the table directly when it already matches the approved read contract. Add a keyed view when the read model needs joins or the database must restrict which fields callers can read. [Public reads and table-backed edits](references/data-access.md#design-public-reads-and-table-backed-edits)

For existing schemas, review the affected model and migrations for portability and suggest fixes with their impact on deployed databases. Preserve established keys, data and API identifiers unless the requested change requires altering them. Compare the old and new model and provider SQL before accepting a mapping refactor. Use the smallest relevant checks and name any provider, version or live behavior that remains unverified.
