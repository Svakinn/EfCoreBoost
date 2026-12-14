---
name: efcore-boost
description: Build, change, or review persistence in .NET applications using EfCore.Boost. Use for Boost entity mappings, DbContext configuration, repositories, units of work, migrations, and SQL Server, PostgreSQL, or MySQL behavior when Boost is requested or referenced.
---

# EfCore.Boost

Before choosing a pattern, read [getting started](references/getting-started.md) and identify the consuming project's target framework, resolved Boost/EF Core/provider packages, server version where relevant, and existing context, DI and migration conventions. Confirm version-sensitive APIs against the installed packages. Respect the application's editor configuration and public contracts.

## Workflows

| Task | Read |
| --- | --- |
| Define or change tables, columns, keys, relationships, indexes or concurrency | [Entity mapping](references/entity-mapping.md), then the relevant section of the [attribute reference](references/attributes.md) |
| Configure contexts, factories or DI | [DbContext and DI](references/context-and-di.md) |
| Read, write, compose queries, run transactions, import or shape data | [Repositories and units of work](references/data-access.md) |
| Create a database, generate migrations, deploy or change providers | [Database lifecycle](references/database-lifecycle.md) and the relevant [provider notes](references/providers.md) |
| Map a view or call a function or stored procedure | [Routines and views](references/routines-and-views.md) |
| Verify changes or diagnose model, package or analyzer issues | [Testing](references/testing.md) or [troubleshooting](references/troubleshooting.md) |
| Review or refactor an existing implementation | [Review checklist](references/review-checklist.md), then the references for the affected paths |

For most new tables, use `[DbAutoUid] public long Id { get; set; }` for the primary key. Where a GUID is required, normally initialize it in .NET with `Guid.NewGuid()`. Use a Boost semantic string attribute where it fits, or `[StrMed]` for an ordinary medium-length string. For simple one-to-many relationships, declare the FK property and put `[ForeignKey(nameof(ParentId))]` on the dependent navigation. Use focused Fluent configuration for behavior the attributes cannot express.

Declare composite key members in order on the entity class using `[PrimaryKey]` for a table or `[ViewKey]` for a Boost view. Use `[Column(Order = …)]` when the physical column order of a new table should also be explicit. [Composite keys](references/entity-mapping.md#composite-keys)

Leave optimistic concurrency off by default. Add concurrency tokens only for an explicit requirement. Numeric identity generation is independent of concurrency. Prefer the existing Boost repositories, scoped work boundaries and factories. Use database permissions when reads must be enforced.

For reviews, distinguish behavior defects from style preferences. Preserve effective schema and data unless a change is authorized. Compare the old and new model and provider SQL before accepting a mapping refactor. Use the smallest relevant checks and name any provider, version or live behavior that remains unverified.
