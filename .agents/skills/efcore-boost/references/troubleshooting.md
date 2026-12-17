# Troubleshooting

| Symptom | Check |
| --- | --- |
| Boost attribute seems ignored | Confirm the loaded type is registered and its property is mapped, the namespace is correct, the resolved package exposes the attribute, and the context calls `ApplyEfBoostConventions`. Inspect finalized metadata and SQL rather than guessing from the attribute name. |
| Table, view or FK name changed unexpectedly | Check the default schema, `DbSchema` or `HasDbSchema`, the entity name, MySQL prefixes, the order of mapping configuration, and shadow FK discovery. Inspect the effective relational model. |
| Fluent API yields different DDL or save behavior | Apply Boost conventions after registering the Fluent mappings. Verify provider defaults, schema and table/view mapping, concurrency metadata and interceptor registration. For unexpected SQL, compare the effective model with the intended mapping. [Fluent mapping](entity-mapping.md#fluent-mapping-for-entities-used-as-dtos) · [Verification](testing.md) |
| Revision never advances or a background update raises a revision conflict | Check interceptor registration, one nonnullable `int` or `long` counter, tracked state and the original revision. With `[AutoIncrement]`, the application chooses when to compare the submitted revision with current database data. Inspect `IsConcurrencyToken` for unintended automatic EF enforcement. Direct updates must handle revision advancement explicitly. [Revision strategies](entity-mapping.md#optional-optimistic-concurrency) |
| Model-only check tries to connect | Check whether MySQL version autodetection is running, Azure authentication opens an external path, or startup provisioning runs as part of building the context. Use explicit safe model-only options when possible. |
| `dotnet ef` creates migrations for the wrong model or provider | Check the table context factory, explicit `--context`, `--connName`, working directory and settings casing, migration assembly, visible provider snapshot and tool compatibility. [Deployment workflow](database-lifecycle.md) |
| Query references multiple context instances | Compose the LINQ query from one context, project cross-table data via a SQL view or materialize separate queries within their owning UoWs. [Read architecture](data-access.md#design-public-reads-and-table-backed-edits) |
| View read misses pending table writes | Read after commit or explicitly enlist the view context on the table UoW's connection and current transaction. Check connection identity, provider and transaction ownership. [Cross-context transactions](data-access.md#cross-context-transactions) |
| Query fails after service returns | Deferred queries, streams and repositories belong to the creating context. Materialize inside that work unit and obtain a new repository after replacing the context. |

## Async diagnostics

Check the actual analyzer delivered by the package. The inspected rules use these IDs:

- `EFB0001` and `EFB0005` flag selected unawaited Boost UoW and repository tasks.
- `EFB0002` and `EFB0006` flag selected synchronized UoW and repository calls inside async methods.
- `EFB0003` flags selected sync EF LINQ terminals in async code. `EFB0004` flags blocking on EF query tasks.

Prefer real async alternatives such as `SaveChangesAsync`, `RowByKeyUnTrackedAsync` and `ToListAsync`. Pass cancellation when supported. Check the signature before applying a rename or code fix, especially for transaction callbacks, which can require a different delegate shape. Build and review the behavior even if no diagnostic appears.
