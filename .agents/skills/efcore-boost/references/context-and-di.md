# DbContext, factories and DI

## Table and view contexts

The preferred EfCore.Boost architecture for a database with both tables and SQL views is two distinct EF Core `DbContext` types targeting the same underlying database. This provides separate EF models and focused application interfaces with one migration owner. A table-only application or an application with a chosen combined tables-and-views model can use a single context. Preserve the chosen context boundaries and migration ownership when adapting the examples below.

| Responsibility | Table context | View context |
| --- | --- | --- |
| EF mappings | Physical tables, relationships, constraints and indexes | Flat SQL view models with stable `[ViewKey]` identities |
| Conventions | Apply `ApplyEfBoostConventions` | Apply the same conventions and logical schema or prefix |
| Seed data | Model-managed seed rows with `HasData` where appropriate | Read views over the seeded tables |
| UoWs | `UowFactory<TContext>` with write repositories, plus table-backed `ReadUowFactory<TContext>` | `ReadUowFactory<TContext>` with focused `EfReadRepo<T>` getters |
| Schema deployment | EF migrations and snapshots, with the Migrate project owning SQL object deployment | Physical view definitions delivered through the table context's migration/deployment workflow |

Use an ordinary EF Core `DbContext` with a public constructor taking `DbContextOptions<TContext>` for each context. Register only the relevant entity types through standard `DbSet<T>` properties or explicit registration. Relationships and navigations must stay within their context's model. View entities can project identifiers and joined values as scalar fields. Configure model-owned static lookup seed rows on the table context after mapping, using deterministic seed values when they belong in migrations. Keep operational seeding in the migration/import workflow.

The billing sample defines `BillingTableContext` and `BillingViewContext` with a common logical schema. `BillingWrites` and `BillingReads` use the table context, while `BillingReports` uses the view context. [Context example](../assets/billing/BillingContext.cs.txt) · [UoW and named connection example](../assets/billing/BillingData.cs.txt)

## Context creation and configuration

The configuration overload of `EfCore.Boost.SecureContextFactory.CreateDbContext<TContext>` selects the provider and context options. Select a named entry explicitly, or use `DefaultAppConnName` and `DBConnections:<name>`. The entry contains `Provider` and `ConnectionString`. Common provider names include `SqlServer`, `PostgreSql`, and `MySql`. Use environment variables or another secret provider for actual credentials.

For a connection named Billing, hierarchical environment settings include `DefaultAppConnName=Billing`, `DBConnections__Billing__Provider=PostgreSql` and `DBConnections__Billing__ConnectionString`. The inspected configuration reads PostgreSQL's version from `DBConnections:<name>:Postgres:ServerVersion`. On MySQL, inspect `DBConnections:<name>:MySql:ServerVersion` and `ServerType`. Supply the actual MySQL version in offline design or model checks to avoid server autodetection. [Provider details](providers.md)

For the two-context architecture, choose explicit named entries such as `BillingTables` and `BillingViews` in `DBConnections`. Point both to the same server, database and compatible provider/version settings. Use appropriate credentials for each role. The table profile serves writes and authorized table reads. The view profile can use a database principal with read permissions limited to the approved views and required read-only routines. Grant the migration/deployment identity the separate privileges it needs. For a local application using one connection profile, pass that name explicitly to both kinds of UoW.

The billing factory defaults to `BillingTables` for `Read()` and `Write()`, and `BillingViews` for `Report()`. Configure both names when using those defaults. The names are application conventions. Boost's configuration overload accepts the name selected by the caller.

The config-backed factory composes `AutoIncrementConcurrencyInterceptor` and, by default, the UTC session interceptor. With custom `DbContextOptions` or the lower-level factory overloads, attach the required Boost interceptors explicitly. For example, use `optionsBuilder.AddInterceptors(new AutoIncrementConcurrencyInterceptor())` on a custom options path if the model uses `[AutoIncrement]` or `[AutoIncrementConcurrency]`. The interceptor advances the revision in either mode. The choice of attribute and application logic determines when conflicts are checked. Ensure runtime, design-time and tests apply the same model and provider conventions.

## Factories and ownership

For new application services, prefer injecting a lightweight application UoW factory, creating a fresh UoW when the operation needs database access and disposing it at the operation boundary. Direct UoW construction is convenient in migration tools and console programs. Scoped DI-owned UoWs and existing creation strategies are supported alternatives.

- For reads, use a concrete class derived from `ReadUowFactory<TContext>` or `DbReadUow<TContext>`. For writes, derive from `UowFactory<TContext>` or `DbUow<TContext>`. Expose repository getters that bind to the current `Ctx`. Prefer `Func<TContext>` or the appropriate factory interface to integrate with an existing creation policy.
- Boost's `IUowFactory<TContext>` creates **contexts**. The application's injected factory creates **units of work** and chooses the operation's connection entry. Register a stateless configuration-backed app factory as singleton if useful, or use a scoped service when it depends on scoped inputs. The operation owns the UoW it creates and disposes it in a `using` scope. If DI creates a scoped UoW, let DI dispose it. [Registration and factory example](../assets/billing/BillingData.cs.txt)
- Keep each UoW's context within its operation or scope. Use separate focused UoWs for table and view operations, and materialize queries within the originating context. Avoid using a live context concurrently, holding it in a singleton, or returning a query or stream that outlives it. Factories are useful for fresh contexts in background loops and for independent transactions.
- Treat the ownership of a supplied `DbConnection` separately from the context. The connection-taking factory path uses non-owning options. The `IConnectionAwareUowFactory<TContext>` path lets a UoW acquire and retain its own connection across context resets and dispose it with the UoW. Never close or dispose a borrowed connection merely because a context is replaced.
- Use the configured Azure authentication path when required. Boost uses a SqlClient token callback for Azure-authenticated SQL Server connections. Verify expiry, reconnection and pooling against your authentication mode.

Design-time factory and startup-project setup for the table context are covered in [database lifecycle](database-lifecycle.md). Context reset and explicit cross-context transaction sharing are in [data access](data-access.md#cross-context-transactions).
