# Routines and views

## Keyed view

Map a read model with `[ViewKey(nameof(Id))]` or list all composite key members in order on `[ViewKey]`. The composite list configures the EF key directly. Ensure the view SQL returns a single row per key tuple, with nonnullable, stable members. Use the view's `SELECT` list to control physical column order. Verify the EF key member sequence separately. Supply `[DbSchema]` if the view uses a different schema or physical name. [Table and view key order](entity-mapping.md#composite-keys)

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

Expose a keyed view as an EF `DbSet<T>` and through `EfReadRepo<T>`. For Fluent mapping, use `HasViewKey(nameof(...)).ToView(name, schema)` where the installed package preserves explicit view mapping, or apply a targeted EF mapping after the Boost pass and verify the table mapping is removed. Keyless EF views are suitable for query-only cases where no unique key exists. A keyless result cannot use repository key lookup.

The [billing model](../assets/billing/Entities.cs.txt) maps `InvoiceSummary` with the invoice ID as the view key. Add the matching view after the table in the provider's deployment SQL. For SQL Server, one definition is:

```sql
CREATE OR ALTER VIEW [billing].[InvoiceSummary] AS
SELECT [Id], [CustomerId], [Total] FROM [billing].[Invoice];
```

For PostgreSQL, use `CREATE OR REPLACE VIEW` with identifiers matching the generated model, such as `billing."InvoiceSummary"`. MySQL uses schema-prefixed names such as `billing_InvoiceSummary` and `billing_Invoice`. Verify column names, aliases, uniqueness and result types on the actual schema. SQL Server view statements can require a new batch. Use the project’s existing SQL splitter or deployment tooling. [Database deployment](database-lifecycle.md)

## Routines

Choose a UoW method by result shape and confirm the overloads on the installed package. On the inspected line:

- `RunRoutineNonQueryAsync` performs a command. `RunRoutineLongAsync` or `RunRoutineStringAsync` reads one scalar.
- `RunRoutineLongListAsync` reads a list of first-column values. `RunRoutineQueryAsync<TResult>` materializes a mapped result type. `SetUpRoutineQuery<TResult>` builds a no-tracking query through EF raw SQL.
- Pass runtime values as `DbParmInfo` parameters. For example, inside a UoW use `RunRoutineLongAsync("billing", "FindInvoiceId", [new DbParmInfo("number", number)], ct)` after deploying the appropriate provider routine. Check parameter names and types, and choose routine identifiers from trusted code.
- For SQL Server and MySQL, routine helpers call stored procedures on the ADO path. On PostgreSQL use procedures for `CALL`, scalar functions for `SELECT`, and set-returning functions for row queries. MySQL names follow the Boost logical-schema prefix. Keep each provider SQL definition and its result contract explicit.
- SQL Server `EXEC` and MySQL `CALL` can be noncomposable through EF. Materialize at the execution boundary. Check OUT parameter handling on the actual helper path. The EF tabular query path creates input parameters rather than providing a general OUT-parameter contract.

Test physical deployment, parameter binding, type conversions, row shape and transaction behavior through the actual provider. Separate routine calls with side effects from read-only operations even if both method types are technically accessible on a read UoW.
