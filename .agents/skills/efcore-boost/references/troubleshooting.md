# Troubleshooting

| Symptom | Check |
| --- | --- |
| Boost attribute seems ignored | Confirm the loaded type is registered and its property is mapped, the namespace is correct, the resolved package exposes the attribute, and the context calls `ApplyEfBoostConventions`. Inspect finalized metadata and SQL rather than guessing from the attribute name. |
| Table, view or FK name changed unexpectedly | Check default schema, `DbSchema`, entity name, MySQL prefixes, the timing of Fluent overrides, and shadow FK discovery. Older releases may overwrite earlier Fluent schema or cascade configuration. |
| Fluent API yields different DDL or save behavior | Check the helper's effect on the final model and save pipeline. `HasViewKey(params string[])` sets key properties, but a table mapping can remain alongside `ToView`. Fluent-only counters can miss automatic advancement. Compare metadata and save behavior and use attributes or provider-aware EF configuration when needed. [Confirmed package differences](getting-started.md#verified-mapping-differences) |
| Optimistic update never advances or always conflicts | Check interceptor registration, one nonnullable counter, tracked state, and original version on disconnected updates. Test the stale writer separately. For bulk and set-based operations, use a deliberate predicate/version strategy. |
| Model-only check tries to connect | Check whether MySQL version autodetection is running, Azure authentication opens an external path, or startup provisioning runs as part of building the context. Use explicit safe model-only options when possible. |
| `dotnet ef` creates migrations for the wrong provider | Check startup/design factory, `--connName`, working directory and settings casing, migration assembly, visible provider snapshot and tool compatibility. [Deployment workflow](database-lifecycle.md) |
| Query fails after service returns | Deferred queries, streams and repositories belong to the creating context. Materialize inside that work unit and obtain a new repository after replacing the context. |

## Async diagnostics

Check the actual analyzer delivered by the package. The inspected rules use these IDs:

- `EFB0001` and `EFB0005` flag selected unawaited Boost UoW and repository tasks.
- `EFB0002` and `EFB0006` flag selected synchronized UoW and repository calls inside async methods.
- `EFB0003` flags selected sync EF LINQ terminals in async code. `EFB0004` flags blocking on EF query tasks.

Prefer real async alternatives such as `SaveChangesAsync`, `RowByKeyUnTrackedAsync` and `ToListAsync`. Pass cancellation when supported. Check the signature before applying a rename or code fix, especially for transaction callbacks, which can require a different delegate shape. Analyzer coverage differs by version. Build and review the behavior even if no diagnostic appears.
