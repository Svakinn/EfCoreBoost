# DbContext, factories and DI

Use an ordinary EF Core `DbContext` with a public constructor taking `DbContextOptions<TContext>`. Expose standard `DbSet<T>` properties or register entities explicitly. Use the mapping order in the [billing context](../assets/billing/BillingContext.cs.txt). Seed model-owned, static lookup rows after mapping when they belong in migrations. Keep operational seeding separate.

## Context creation and configuration

The configuration overload of `EfCore.Boost.SecureContextFactory.CreateDbContext<TContext>` selects the provider and context options. Select a named entry explicitly, or use `DefaultAppConnName` and `DBConnections:<name>`. The entry contains `Provider` and `ConnectionString`. Common provider names include `SqlServer`, `PostgreSql`, and `MySql`. Use environment variables or another secret provider for actual credentials.

For a connection named Billing, hierarchical environment settings include `DefaultAppConnName=Billing`, `DBConnections__Billing__Provider=PostgreSql` and `DBConnections__Billing__ConnectionString`. The inspected configuration reads PostgreSQL's version from `DBConnections:<name>:Postgres:ServerVersion`. On MySQL, inspect `DBConnections:<name>:MySql:ServerVersion` and `ServerType`. Supply the actual MySQL version in offline design or model checks to avoid server autodetection. [Provider details](providers.md)

The config-backed factory composes `AutoIncrementConcurrencyInterceptor` and, by default, the UTC session interceptor. With custom `DbContextOptions` or the lower-level factory overloads, attach the required Boost interceptors explicitly. For example, use `optionsBuilder.AddInterceptors(new AutoIncrementConcurrencyInterceptor())` on a custom options path if the model uses a Boost version counter. Ensure runtime, design-time and tests apply the same model and provider conventions.

## Factories and ownership

- For reads, use a concrete class derived from `ReadUowFactory<TContext>` or `DbReadUow<TContext>`. For writes, derive from `UowFactory<TContext>` or `DbUow<TContext>`. Expose repository getters that bind to the current `Ctx`. Prefer `Func<TContext>` or the appropriate factory interface to integrate with an existing creation policy.
- Boost's `IUowFactory<TContext>` creates **contexts**. The application's injected factory creates **units of work** and chooses the operation's connection entry. Register a stateless configuration-backed app factory as singleton if useful, or use a scoped service when it depends on scoped inputs. The operation owns the UoW it creates and disposes it in a `using` scope. If DI creates a scoped UoW, let DI dispose it. [Registration and factory example](../assets/billing/BillingData.cs.txt)
- Keep one context/UoW per operation or scope. Avoid using a live context concurrently, holding it in a singleton, or returning a query or stream that outlives it. Factories are useful for fresh contexts in background loops and for independent transactions.
- Treat the ownership of a supplied `DbConnection` separately from the context. The connection-taking factory path uses non-owning options. In builds with `IConnectionAwareUowFactory<TContext>`, a UoW can acquire and retain its own connection across context resets and dispose it with the UoW. Standalone SQL Server ownership and Azure token-refresh behavior changed on the .NET 10 development line. Check the installed release before relying on internal ownership or token renewal. Never close or dispose a borrowed connection merely because a context is replaced.
- Use the existing configured Azure path when required. Confirm whether the installed SqlClient/Boost combination uses a fixed token or refresh callback and verify expiry, reconnection and pooling against your authentication mode.

Design-time factory and startup-project setup are covered in [database lifecycle](database-lifecycle.md). Context reset and transaction constraints are in [data access](data-access.md).
