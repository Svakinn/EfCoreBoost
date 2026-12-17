# Routines and views

## Keyed view

Choose the view key according to the granularity of its result. A one-row-per-table-row view can project that table's stable `Id` or `PublicId` as its key. A grouped or joined view may need several key members to uniquely identify each result row. Map those members in order on `[ViewKey]`. Ensure the view SQL returns a single row per key tuple, with nonnullable, stable members. Use the view's `SELECT` list to control physical column order. Verify the EF key member sequence separately. Supply `[DbSchema]` if the view uses a different schema or physical name. [Table and view key order](entity-mapping.md#composite-keys)

```csharp
using EfCore.Boost.Model.Attributes;

[ViewKey(nameof(InvoiceId), nameof(LineNo))]
[DbSchema("billing", "InvoiceLineSummaries")]
public sealed class InvoiceLineSummary
{
    public long InvoiceId { get; set; }
    public int LineNo { get; set; }
}
```

Register each keyed view as an EF `DbSet<T>` in the separate view context and expose it through `EfReadRepo<T>` in a focused read UoW. For Fluent mapping, use `HasViewKey(nameof(...)).ToView(name, schema)` before applying Boost conventions. Verify the finalized view name, key, MySQL prefix where applicable, and that the entity has only a view mapping. Keep its SQL definition in the Migrate project owned by the table context. Keyless EF views are suitable for query-only cases where no unique key exists. A keyless result cannot use repository key lookup. [Context architecture](context-and-di.md#table-and-view-contexts)

## Public query view

The billing example has two flat read models over the same physical tables. `BillingReports` uses `BillingViewContext` and the named `BillingViews` connection. `BillingWrites` and `BillingReads` use `BillingTableContext` and the named `BillingTables` connection. This keeps the EF models and their application interfaces distinct. [View models](../assets/billing/Entities.cs.txt) · [Table and view contexts](../assets/billing/BillingContext.cs.txt) · [Read and write UoWs](../assets/billing/BillingData.cs.txt) · [Provider SQL and migrations](view-creation.md)

| View | Row and key | Reporting fields |
| --- | --- | --- |
| `InvoiceListItem` | One row per invoice, keyed by `PublicId` | Payer ID and name, payer group code and name, line count, `TotalOrig` before discounts and VAT, and the stored invoice total |
| `InvoiceLineListItem` | One row per line, keyed by `InvoicePublicId` and `LineNo` | Payer and payer group, product code and name, product group code and name, quantity, net amount after discounts and before VAT, and VAT amount |

In this example `Invoice.CustomerId` identifies the payer. Each invoice line has a generated `Id` and enforces uniqueness on `(InvoiceId, LineNo)`. The line view uses the invoice's external `PublicId` and the stable line number as its composite key for reporting. If line numbers can change, choose a projected stable line identifier as the view key. The invoice view aggregates line count and original amounts by invoice before joining. An invoice without lines returns zero for both values. The line view uses left joins through `ProductId` for the optional product and product group, so a manual line or an ungrouped product remains visible. Product codes come from the product table. The payer's group is optional in both views. These views show current group memberships, which is useful for current reporting. Store the posted classification separately when historical reports must preserve it.

## OData and Excel reporting

Use the invoice feed for invoice counts and totals by payer or payer group. Use the line feed for product and product-group reporting, including net and VAT by payer. Summing the line amounts from the line feed keeps every amount at its own grain. Invoice totals belong in the invoice feed, where each invoice appears once.

The flat fields let OData clients filter, sort and select reporting columns without expanding an entity graph. Build the EDM from `BillingReports`, establish the authorized base query and page the results. Use the repository's shaped OData path for `$select`. Excel can load the resulting rows and group or pivot by payer, payer group, product and product group. For example, an endpoint exposing the invoice line feed can accept the following query.

```text
/odata/InvoiceLines?$filter=PayerGroupCode eq 'TRADE'&$orderby=ProductGroupName,ProductCode,InvoicePublicId,LineNo&$select=PayerName,PayerGroupName,ProductCode,ProductName,ProductGroupName,NetAmount,VatAmount
```

For server-side grouping via OData `$apply`, explicitly implement and validate an aggregation endpoint and check provider translation. Boost's inspected repository query-plan helpers handle filtering, ordering, paging and shaping without applying `$apply`. Use client-side grouping over the paged export or a dedicated summary view where appropriate. On an endpoint that implements aggregation, the following groups net and VAT by payer group and product group. [OData query options](https://learn.microsoft.com/en-us/odata/webapi-8/fundamentals/query-options) · [Repositories and OData](data-access.md#optional-bulk-and-odata)

```text
?$apply=groupby((PayerGroupCode,ProductGroupCode),aggregate(NetAmount with sum as NetTotal,VatAmount with sum as VatTotal))
```

This is a good fit for CQRS. The write model preserves relationships and amounts, while each view defines the rows and fields its consumers need. An invoice export, a line export and a monthly rollup can each have a view when their shapes differ. Tune the underlying joins, filters and indexes against representative execution plans. A targeted EF projection can also generate efficient SQL, and an ordinary view still evaluates its query. [EF Core query performance](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying)

## Routines

For a portable routine contract, use input parameters and return the result as a scalar, a one-column list or a tabular result set. Use a non-query helper for side effects. OUT, INOUT and OUTPUT parameters are provider-specific and should be used only when the application's provider-specific contract calls for them. A mapped view model can also represent a routine result with the same shape and key semantics. Expose a physical view through a read repository, and expose a routine through a typed UoW method.

Choose a UoW method by result shape and confirm the overloads on the installed package. Run table writes through a table UoW. Read-only routine paths belong in the focused read UoW whose model and authorized connection match the result and access requirements. On the inspected line:

- `RunRoutineNonQueryAsync` performs a command. `RunRoutineLongAsync` or `RunRoutineStringAsync` reads one scalar.
- `RunRoutineLongListAsync` reads a list of first-column values. `RunRoutineQueryAsync<TResult>` materializes a mapped result type. `SetUpRoutineQuery<TResult>` builds a no-tracking query through EF raw SQL.
- Pass runtime values as `DbParmInfo` parameters. For example, inside a UoW use `RunRoutineLongAsync("billing", "FindInvoiceId", [new DbParmInfo("number", number)], ct)` after deploying the appropriate provider routine. Check parameter names and types, and choose routine identifiers from trusted code.
- For SQL Server and MySQL, routine helpers call stored procedures on the ADO path. On PostgreSQL use procedures for `CALL`, scalar functions for `SELECT`, and set-returning functions for row queries. MySQL names follow the Boost logical-schema prefix. Keep each provider SQL definition and its result contract explicit.
- SQL Server `EXEC` and MySQL `CALL` can be noncomposable through EF. Materialize at the execution boundary. Check OUT parameter handling on the actual helper path. The EF tabular query path creates input parameters rather than providing a general OUT-parameter contract.

Test physical deployment, parameter binding, type conversions, row shape and transaction behavior through the actual provider. Separate routine calls with side effects from read-only operations even if both method types are technically accessible on a read UoW.
