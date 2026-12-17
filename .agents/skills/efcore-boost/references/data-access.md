# Repositories and units of work

Import `EfCore.Boost.DbRepo` for repositories and `EfCore.Boost.UOW` for UoWs. The underlying set is EF Core `DbSet<T>` via `DbContext.Set<T>()`. Register it once in the model and expose it through a Boost repository getter where needed. Boost does not require a second entity registry or generic wrapper.

| Operation | Usual surface |
| --- | --- |
| Queries, lookups, views | `DbReadUow<TContext>` with `EfReadRepo<T>` or `IReadRepo<T>` |
| Tracked writes | `DbUow<TContext>` with `EfRepo<T>` or `IRepo<T>` |
| Convenience lookup by one `long` key | `EfLongIdReadRepo<T>` or `EfLongIdRepo<T>` where this matches the actual model |
| Query composition | `QueryUnTracked()` for reads and `QueryTracked()` when entities need tracking. Compose with EF LINQ and materialize within the UoW. |

The standard generated `long Id` lets table repositories use a consistent single key for lookups, including lookup, association and detail tables. `RowByKeyUnTrackedAsync` and `RowByKeyTrackedAsync` accept EF key values, in key order for a composite exception or a composite-key view. Use the overload accepting a `CancellationToken` where available. Prefer `QueryUnTracked()` with an explicit filter for uniquely indexed business identifiers, public GUIDs or tenant-scoped reads. Keep authorization predicates in the base query.

The read UoW is an application-level surface. Expose read repositories and omit write methods in query services. Raw SQL, routine, transaction and ADO APIs can still exist on the read base class. Use deployment credentials or database roles when read-only execution must be enforced. Direct `GetDbContext()` is gated by `AllowDbContextAccess`. If exposing it, carry the same lifecycle and security boundary. [Read and write examples](../assets/billing/BillingData.cs.txt)

## Design public reads and table-backed edits

Use a simple CQRS split by default when asked to design a database interface. For applications with tables and views, prefer a table context and a distinct view context sharing the same database. Table-only applications can use one context with separate read and write UoWs. Preserve established application contracts when refactoring. [Table and view contexts](context-and-di.md#table-and-view-contexts) · [Single-store CQRS](https://learn.microsoft.com/en-us/azure/architecture/patterns/cqrs#separate-models-in-a-single-data-store)

- **Queries.** Use `EfReadRepo<T>` in a `DbReadUow<TContext>` or `ReadUowFactory<TContext>` over the table context when the table matches the approved read contract. Use the view context for flat keyed SQL views that project joined data or approved subsets for APIs and reporting. For OData, build the EDM from the focused read UoW, check the exposed sets, fields and navigations, and apply authorization and tenant filters before client shaping. Keep `$expand` off for a flat view. Check generated SQL and execution plans when performance matters. [Public view example](routines-and-views.md#public-query-view) · [View creation and migration](view-creation.md)
- **Edits and management.** Use `EfRepo<T>` over the table context in a `DbUow<TContext>` or `UowFactory<TContext>` for tracked loads, inserts, updates and deletes. Keep related changes that share an invariant or transaction in the same table write UoW.
- **Repository scope.** Create more UoWs when features need different access surfaces. An invoice query service can depend on a view UoW, invoice editing can use header and line repositories in the table context, and customer management can have its own table write UoW. Expose only the repositories each feature uses. Use separate named connections for table and view UoWs where access differs. Grant the view connection access to the required physical views under a restricted database principal when database-enforced access is required.
- **Specific lookups.** Start with a filtered view or read-repository query. Consider a parameterized routine when a specific lookup needs one, and verify the contract on every target provider. [Routine helpers](routines-and-views.md#routines)

A catalog that can expose its full approved table shape can use a getter such as `public EfReadRepo<Product> Products => new(Ctx, DbType);`. The [billing report example](routines-and-views.md#public-query-view) uses separate invoice and line views because the reports need different joins, totals and grouping fields.

Compose EF LINQ queries using repositories bound to the same context instance. Place suitable cross-table joins and aggregation inside SQL views, then query those flat results through the view UoW. When separate contexts are needed for different queries, materialize each operation separately and combine results in application code where appropriate. Sharing a database or connection leaves each context with its own query provider and change tracker.

## Saves and transactions

- `Add` and `Delete` stage changes. Stamp the row's `LastChanged` from the application's UTC clock on insert and update, including modifications to association entities. Await the UoW's `SaveChangesAsync(ct)` within the operation. Boost's write UoW can normalize tracked PostgreSQL DateTime values and truncate added or modified strings to model max length. Add explicit app validation when rejection is the desired behavior. A direct EF save or bulk path may behave differently.
- For an invariant spanning multiple I/O steps, use `RunInTransactionAsync(async token => { ... }, ct: ct)`. Save explicitly where needed inside the callback. Await operations sequentially on the same UoW, and avoid retry-unsafe external side effects inside an execution strategy callback. A second UoW is independent unless the app explicitly shares a connection and transaction through a supported path.
- `DeleteWhereAsync` executes a set-based delete immediately. Bulk insert/delete also execute directly and may leave tracked state stale. EF change tracking and save interceptors do not automatically handle these paths. Supply `LastChanged` on bulk inserts and set-based updates, and handle replicated deletes through the application's deletion strategy. Use explicit state reconciliation or a fresh UoW before further tracked work. [Change timestamps and delta replication](delta-replication.md)

### Cross-context transactions

Keep normal transactional writes inside `RunInTransactionAsync` on the table write UoW. A later view query usually runs independently after the table transaction commits. When a view query must observe changes in an active table transaction, explicitly enlist the view context using the same physical `DbConnection` and the same `DbTransaction`. Both contexts must use compatible relational provider settings. The connection's authenticated identity must have the necessary access to both operations. Independently configured table and view credentials cannot participate through one shared connection. [EF Core cross-context transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions#cross-context-transaction)

The [billing write UoW](../assets/billing/BillingData.cs.txt) contains `ReadReportInCurrentTransactionAsync`, a narrowly scoped view query inside an active table transaction. It creates the view context with `SecureContextFactory.CreateDbContext<BillingViewContext>(Configuration!, ConfigName!, connection: Ctx.Database.GetDbConnection())`, using the table UoW's configured connection profile. It enlists using `Database.UseTransactionAsync` and `Ctx.Database.CurrentTransaction.GetDbTransaction()` and reads through an `EfReadRepo<InvoiceListItem>`. The table UoW owns commit, rollback and disposal. Save pending table changes before querying the view, await both operations sequentially, and dispose the enlisted context before the transaction completes. Do not reset contexts while an active transaction uses them. Verify the released Boost overload and provider support. With retrying execution strategies, replay the whole transaction as a unit with safe state and external side effects. [EF Core connection resiliency](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency#execution-strategies-and-transactions)

### When to use SaveChangesAndNew

For normal web requests and other short-lived operations, use `SaveChangesAsync(ct)` and dispose the request-scoped UoW when the request ends. Keep the same context while the operation still needs its tracked entities.

Reserve `SaveChangesAndNewAsync(ct)` and `SaveChangesAndNewSynchronized()` for long-running jobs that read and write large volumes, such as a data migration or replication loop, when tracked rows are building up. Use it at a completed batch boundary. It saves the pending changes, replaces the context and disposes the previous one so EF can release that batch's change tracker. Release application references to the old entities and deferred queries as well.

Reacquire repositories from the UoW for the next batch. Carry forward scalar keys or checkpoints and reload any entities you still need. Reset outside active transactions, including externally started EF transactions. A failed creation of the replacement context preserves the existing context. A save can succeed before a reset error, so confirm what committed before replaying writes. Follow the [context ownership rules](context-and-di.md#factories-and-ownership).

## Optional bulk and OData

`BulkInsertAsync(items, includeIdentityValues: false, ct: ct)` is for batches. Use explicit ID preservation for a deliberate replay or import, including initial CSV seeding where stable seed IDs are preferred, and test the next generated key. On MySQL, InnoDB advances the identity counter for larger explicit IDs. Verify rollback and generated-key continuity on the target provider. [CSV seed import](seed-import.md) · [Provider checks](providers.md)

For OData, establish the authorized base query before applying client shaping and set explicit limits for page size, projection and expands. If using `GetModel()`, verify the exposed surface. On the inspected line it discovers public UoW properties declared as `EfRepo<>`, `EfReadRepo<>`, `EfLongIdRepo<>`, or `EfLongIdReadRepo<>` and skips keyless and owned model types. Keep unapproved entities out of the OData surface. Confirm exact query-plan APIs on the installed package.

Inspect `plan.Report` for diagnostics from `BuildODataQueryPlan`. The plan omits disallowed root filters, sorts, and counts. It clamps root `$top` to `MaxTop` when configured. `ApplyODataSelectExpand(plan)` throws `Microsoft.OData.ODataException` for a disallowed projection, including nested filters, sorts, counts, or tops that violate policy. Handle the error at the application boundary. List each allowed expansion path, for example `AllowedExpand: ["Orders", "Orders.Items"]`, and set `MaxExpansionDepth` for the endpoint. Use explicit nested expansions for shaped queries.
