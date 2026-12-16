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

## Design public reads and table-backed edits

Use a simple CQRS split by default when asked to design a database interface. The query and edit surfaces can share one database, context type and model. A separate view is useful when the query needs a different shape or access boundary. For changes to an established interface, preserve its contracts and propose the split where it serves the requested work. [Single-store CQRS](https://learn.microsoft.com/en-us/azure/architecture/patterns/cqrs#separate-models-in-a-single-data-store)

- **Queries.** Use `EfReadRepo<T>` in a `DbReadUow<TContext>` or `ReadUowFactory<TContext>`. Expose the table entity directly when its key and exposed fields already meet the read contract. Use a flat, keyed view when the read needs joined data or the database must expose only an approved subset of fields. For OData, build the EDM from the focused read UoW, check the exposed sets, fields and navigations, and apply authorization and tenant filters before client shaping. Keep `$expand` off for a flat view. Check generated SQL and execution plans when performance matters. [Public view example](routines-and-views.md#public-query-view) · [View creation and migration](view-creation.md)
- **Edits and management.** Use `EfRepo<T>` over tables in a `DbUow<TContext>` or `UowFactory<TContext>` for tracked loads, inserts, updates and deletes. Keep related changes that share an invariant or transaction in the same write UoW.
- **Repository scope.** Create more UoWs when features need different access surfaces. An invoice query service can depend on an invoice view UoW, invoice editing can use header and line repositories, and customer management can have its own write UoW. These UoWs can share a context type. Expose only the repositories each feature uses and grant the read connection access to the required views when enforcing access in the database.
- **Specific lookups.** Start with a filtered view or read-repository query. Consider a parameterized routine when a specific lookup needs one, and verify the contract on every target provider. [Routine helpers](routines-and-views.md#routines)

A catalog that can expose its full approved table shape can use a getter such as `public EfReadRepo<Product> Products => new(Ctx, DbType);`. The [billing report example](routines-and-views.md#public-query-view) uses separate invoice and line views because the reports need different joins, totals and grouping fields.

## Saves and transactions

- `Add` and `Delete` stage changes. Await the UoW's `SaveChangesAsync(ct)` within the operation. Boost's write UoW can normalize tracked PostgreSQL DateTime values and truncate added or modified strings to model max length. Add explicit app validation when rejection is the desired behavior. A direct EF save or bulk path may behave differently.
- For an invariant spanning multiple I/O steps, use `RunInTransactionAsync(async token => { ... }, ct: ct)` on supported versions. Save explicitly where needed inside the callback. Await operations sequentially on the same UoW, and avoid retry-unsafe external side effects inside an execution strategy callback. A second UoW is independent unless the app explicitly shares a connection and transaction through a supported path.
- `DeleteWhereAsync` executes a set-based delete immediately. Bulk insert/delete also execute directly and may leave tracked state stale. EF change tracking and save interceptors do not automatically handle these paths. Use explicit state reconciliation or a fresh UoW before further tracked work.

### When to use SaveChangesAndNew

For normal web requests and other short-lived operations, use `SaveChangesAsync(ct)` and dispose the request-scoped UoW when the request ends. Keep the same context while the operation still needs its tracked entities.

Reserve `SaveChangesAndNewAsync(ct)` and `SaveChangesAndNewSynchronized()` for long-running jobs that read and write large volumes, such as a data migration or replication loop, when tracked rows are building up. Use it at a completed batch boundary. It saves the pending changes, replaces the context and disposes the previous one so EF can release that batch's change tracker. Release application references to the old entities and deferred queries as well.

Reacquire repositories from the UoW for the next batch. Carry forward scalar keys or checkpoints and reload any entities you still need. Reset outside active transactions. Newer builds also guard externally started EF transactions and keep the old context if creating its replacement fails. Verify the installed package's behavior and ownership rules. A save can succeed before a reset error, so confirm what committed before replaying writes.

## Optional bulk and OData

`BulkInsertAsync(items, includeIdentityValues: false, ct: ct)` is for batches. Use explicit ID preservation for a deliberate replay or import, and test the next generated key. Older MySQL builds can reseed using `ALTER TABLE … AUTO_INCREMENT`, which implicitly commits. Check the installed implementation before relying on rollback. Newer builds leave counter advancement to InnoDB. [Provider checks](providers.md)

For OData, establish the authorized base query before applying client shaping and set explicit limits for page size, projection and expands. If using `GetModel()`, verify the exposed surface. On the inspected line it discovers public UoW properties declared as `EfRepo<>`, `EfReadRepo<>`, `EfLongIdRepo<>`, or `EfLongIdReadRepo<>` and skips keyless and owned model types. Keep unapproved entities out of the OData surface. Confirm exact query-plan APIs on the installed package.

In versions with strict projection validation, inspect `plan.Report` for diagnostics from `BuildODataQueryPlan`. The plan omits disallowed root filters, sorts, and counts. It clamps root `$top` to `MaxTop` when configured. `ApplyODataSelectExpand(plan)` throws `Microsoft.OData.ODataException` for a disallowed projection, including nested filters, sorts, counts, or tops that violate policy. Handle the error at the application boundary. List each allowed expansion path, for example `AllowedExpand: ["Orders", "Orders.Items"]`, and set `MaxExpansionDepth` for the endpoint. Use explicit nested expansions for shaped queries.
