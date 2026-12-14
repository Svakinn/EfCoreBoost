# Repositories and units of work

Import `EfCore.Boost.DbRepo` for repositories and `EfCore.Boost.UOW` for UoWs. The underlying set is EF Core `DbSet<T>` via `DbContext.Set<T>()`. Register it once in the model and expose it through a Boost repository getter where needed. Boost does not require a second entity registry or generic wrapper.

| Operation | Usual surface |
| --- | --- |
| Queries, lookups, views | `DbReadUow<TContext>` with `EfReadRepo<T>` or `IReadRepo<T>` |
| Tracked writes | `DbUow<TContext>` with `EfRepo<T>` or `IRepo<T>` |
| Convenience lookup by one `long` key | `EfLongIdReadRepo<T>` or `EfLongIdRepo<T>` where this matches the actual model |
| Query composition | `QueryUnTracked()` for reads and `QueryTracked()` when entities need tracking. Compose with EF LINQ and materialize within the UoW. |

Use real key types and order. `RowByKeyUnTrackedAsync` and `RowByKeyTrackedAsync` accept EF key values, in key order for a composite key. Use the overload accepting a `CancellationToken` where available. Prefer `QueryUnTracked()` with an explicit filter for business identifiers or tenant-scoped reads. Keep authorization predicates in the base query.

The read UoW is an application-level surface. Expose read repositories and omit write methods in query services. Raw SQL, routine, transaction and ADO APIs can still exist on the read base class. Use deployment credentials or database roles when read-only execution must be enforced. Direct `GetDbContext()` is gated by `AllowDbContextAccess` on supported builds. If exposing it, carry the same lifecycle and security boundary. [Read and write examples](../assets/billing/BillingData.cs.txt)

## Saves and transactions

- `Add` and `Delete` stage changes. Await the UoW's `SaveChangesAsync(ct)` within the operation. Boost's write UoW can normalize tracked PostgreSQL DateTime values and truncate added or modified strings to model max length. Add explicit app validation when rejection is the desired behavior. A direct EF save or bulk path may behave differently.
- For an invariant spanning multiple I/O steps, use `RunInTransactionAsync(async token => { ... }, ct: ct)` on supported versions. Save explicitly where needed inside the callback. Await operations sequentially on the same UoW, and avoid retry-unsafe external side effects inside an execution strategy callback. A second UoW is independent unless the app explicitly shares a connection and transaction through a supported path.
- `SaveChangesAndNewAsync` and the synchronized counterpart save and replace the context. Discard old repositories, deferred queries and tracked instances after replacement. Keep reset outside transactions. Newer builds guard an externally started EF transaction and preserve the old context if replacement fails. Verify the package's exact behavior and ownership. A save can succeed before a reset error, so verify the outcome before replaying writes.
- `DeleteWhereAsync` executes a set-based delete immediately. Bulk insert/delete also execute directly and may leave tracked state stale. EF change tracking and save interceptors do not automatically handle these paths. Use explicit state reconciliation or a fresh UoW before further tracked work.

## Optional bulk and OData

`BulkInsertAsync(items, includeIdentityValues: false, ct: ct)` is for batches. Use explicit ID preservation for a deliberate replay or import, and test the next generated key. Older MySQL builds can reseed using `ALTER TABLE … AUTO_INCREMENT`, which implicitly commits. Check the installed implementation before relying on rollback. Newer builds leave counter advancement to InnoDB. [Provider checks](providers.md)

For OData, establish the authorized base query before applying client shaping and set explicit limits for page size, projection and expands. If using `GetModel()`, verify the exposed surface. On the inspected line it discovers public UoW properties declared as `EfRepo<>`, `EfReadRepo<>`, `EfLongIdRepo<>`, or `EfLongIdReadRepo<>` and skips keyless and owned model types. Keep unapproved entities out of the OData surface. Confirm exact query-plan APIs on the installed package.
