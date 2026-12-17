# Verification and integration tests

## Offline checks

Compile the consuming project against its resolved NuGet references. Inspect effective `context.Model` and use `context.Database.GenerateCreateScript()` for a baseline SQL inspection when supported. Verify keys, generation, indexes, nullability, shadow FKs, lengths, precision/scale, defaults, object names and delete actions. Inspect version-token and view metadata when relevant. For PostgreSQL and MySQL, set the server-version options appropriate to the installed provider. MySQL server auto-detection may open a connection. A model-only test can run without one when its version is configured.

For separate models, inspect the table and view contexts independently. Verify the table context owns physical mappings, relationships and seed data and generates the table DDL. Verify the view context maps only the intended views with their stable keys. Check that the named connections target the same database, the UoW repository types use the intended context, and the migration factory and scripts select the table context. Compare physical table DDL before and after a context-only refactor.

For new schemas, verify the generated `long Id`, nonnullable `LastChanged` and `(LastChanged, Id)` index on every physical table, including explicit join entities. Inspect business unique indexes, optional public GUID generation and uniqueness, composite-key exceptions, numeric FK targets, and the ordered keys of views. Check that a view maps to the intended result instead of a physical table. [Entity mapping](entity-mapping.md#tables-and-keys)

For a schema-preserving refactor, keep the old metadata and generated SQL as a baseline and compare against the same EF/provider package versions after the edit. Use model-diff operations or a throwaway migration against the previous snapshot if available. Review diagnostics or warnings against the actual fixtures. [Review checklist](review-checklist.md)

Copy the [billing sample](../assets/billing/) to a temporary directory, strip each final `.txt` suffix, and restore the project. The sample targets .NET 10 and resolves the latest stable Boost 10.x release. Record the resolved version, and pin the selected stable release in the consuming project as described in [getting started](getting-started.md#refresh-generated-package-references). From the sample directory run `dotnet run -- sqlserver`, `dotnet run -- postgresql`, or `dotnet run -- mysql` to inspect both context models and generate the table context's create SQL offline.

To exercise the integration test, create a sibling MSTest project that references Billing and uses compatible `Microsoft.NET.Test.Sdk`, MSTest and `Testcontainers.PostgreSql` packages. Copy [InvoiceInsertTests.cs.txt](../assets/billing-tests/InvoiceInsertTests.cs.txt) as a C# test file. Copy the two [PostgreSQL view SQL files](../assets/billing-views/postgresql/) into the test project's `Views/` directory and add the following project entry. The sibling path keeps test assets outside the Billing project's source glob.

```xml
<ItemGroup>
    <None Update="Views/*.sql" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

From the test project directory run `dotnet test --filter 'FullyQualifiedName=Billing.Tests.InvoiceInsertTests.SavesInvoiceWithGeneratedKey'`. The example creates disposable tables through the table context, deploys the SQL views, writes through the table UoW and checks reporting reads through the view context, including explicit enlistment in a table transaction. The connection names are distinct and use the same test credentials. Test restricted view credentials separately when access control is required.

## Live engines

1. Before Docker-dependent tests, run `docker info`. When Docker is inaccessible, tell the developer whether the engine appears stopped, sandbox access failed, or a test actually ran and failed. Docker Desktop may need to start if the engine is stopped. Skip only the Docker-dependent work and continue with available offline checks. Avoid repeated container initialization. Starting Docker or changing its configuration requires explicit authorization.
2. Reuse the application's integration fixtures or start a disposable engine with a pinned image. Feed the returned connection information through test-only named configuration. Apply the table context's real baseline/upgrade and view SQL objects when testing deployment. For a disposable, model-only smoke test, `EnsureCreatedAsync` on the table context creates the tables, followed by explicit SQL view deployment if needed.
3. Reopen from a second work unit to confirm persisted state. Verify generated IDs and defaults, business uniqueness (including duplicate associations), timestamp assignment and UTC round trips, delta pages for equal timestamps and delete behavior. Check rollback from outside the transaction, view and routine integration, and a stale update from two contexts when concurrency was requested. If using shared transactions, verify the view query observes the pending table writes, both contexts use the same connection and transaction, rollback discards the writes, and disposal leaves the owning UoW usable. Verify the restricted view principal's permitted and denied operations where database-enforced control is required. On bulk replay also check the next generated key and preserved public identities. Exercise interrupted saves or connection replacement when changing lifetime code.
4. Record tests run, providers/images, package versions and blocked cases. Generated SQL, mocks and model inspection establish offline behavior. Real engine results are required to claim transaction, DDL, translation or connection behavior under that engine. Azure SQL identity flows need a separately authorized Azure environment.
