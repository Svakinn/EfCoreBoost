# EfCore.Boost Design Philosophy

EfCore.Boost has been developed around an approach to building database-backed applications that emphasizes explicit data access, database portability and long-term maintainability. Its library, templates and AI skills express that philosophy in different ways.

| Component | What it provides |
| --- | --- |
| Library | Provider-aware model conventions, repositories, units of work, routines and database utilities. |
| Templates | A practical architecture for developing, testing and deploying a database and its application-facing data layer. |
| AI skills | Technical knowledge, design guidance and repeatable development workflows that an agent can apply to a project. |

Together they provide a coherent starting point. A developer can adopt the whole approach or select the components that suit an existing application and its requirements.

## Database design

The preferred model design keeps the intent of tables, columns, keys and relationships explicit. Boost attributes allow that intent to be expressed directly on the model, with equivalent Fluent API configuration available for projects that keep persistence mappings separate from their domain classes.

The following are preferred design choices for new schemas. Each can be adapted to the application's needs.

| Preferred design | Rationale and alternatives |
| --- | --- |
| A generated `long Id` on each physical table, including junction and lookup tables, with explicit unique indexes for business keys. | Gives rows an independent identity, simplifies foreign keys and provides a consistent repository lookup and replication pattern. Natural, composite and GUID primary keys are valid when they suit the domain or an existing schema. An additional surrogate key and its indexes consume storage. |
| An application-generated, uniquely indexed `Guid PublicId` where independent public or distributed identity is needed. | Keeps internal relationships numeric while providing a stable external identifier. An application can use its existing identifier scheme, including a GUID primary key. Public identifiers still require authorization and ownership checks. |
| UTC `DateTime` for persisted point-in-time values with a `Utc` suffix on the property and column name. | Makes the storage convention visible in application code and SQL. Normalize offset-bearing input before storage, and preserve original offsets separately when the business requires them. Calendar dates and local-time requirements follow their own semantics. |
| A UTC `LastChangedUtc` column indexed with the row key on each table. | Makes incremental synchronization and deterministic paging easier to introduce across an application. Timestamp assignment and index maintenance add work. An application can track changes selectively or use a dedicated change feed. Timestamp-based replication also needs a deletion and checkpoint strategy. |
| Application-assigned dates and ordinary defaults, with database generation for IDs and shared allocation or coordination. | Keeps value assignment consistent across providers. An existing database may own timestamps, defaults or other values, and that contract should be respected. |
| Explicit delete behavior. | Gives the developer control over dependent rows and keeps cascade behavior aligned with the application's invariants. |
| Application-controlled revision checks where needed. | Prefer an `int` marked `[AutoIncrement]` for stale-edit detection. User edits compare the submitted revision with the current database value, while imports and background jobs can proceed without that check. Use an atomic conditional write when the revision must match at the moment of saving. Reserve `[AutoIncrementConcurrency]` for an explicit requirement to check every tracked update and delete. |
| Semantic string and decimal attributes and explicit model constraints. | Documents the intended size, precision and uniqueness of stored values. Exact lengths, native EF Core annotations and Fluent configurations can express application-specific contracts. |
| Unicode text with case-insensitive comparisons for ordinary business applications. | Supports search and lookup across providers. Choose collation, accent sensitivity and sorting rules for the application's language, region and domain. |

These preferences are especially useful in greenfield systems, where the benefits of a consistent design can accumulate as the application grows. When extending a deployed database, preserving its keys, data, constraints and migration history may be the most important consideration.

Some behavior comes directly from Boost's runtime conventions. For example, applying `ApplyEfBoostConventions` configures provider-aware mappings, and ordinary foreign key relationships default to restricted deletion unless an applicable override is configured. The semantics of an attribute or API still apply when a developer chooses an alternative architecture. Inspect the effective EF model and generated SQL to confirm the resulting behavior.

[Model building and provider considerations](./ModelBuilding.md)

## Application-facing database access

EfCore.Boost encourages applications to access the database through focused units of work. A UoW defines a transaction and context lifetime and exposes the repositories or routines needed by a particular part of the application. The developer decides the scope and granularity of these interfaces.

For new services, prefer a lightweight injected factory that creates a fresh UoW when needed, and use async database I/O. OData is particularly useful for flexible read APIs, with ordinary application endpoints for business writes. Portable database routines use input parameters and return scalar values or rows. Each of these defaults can be adapted to the application's own contracts.

For applications that use both physical tables and SQL views, the preferred design is two EF Core contexts over the same database.

- The table context maps the physical model, owns its migrations and supports writes and table-backed reads.
- The view context maps flat read models for reporting, APIs, OData and other consumers. A focused read UoW can expose the approved queries, with restricted database credentials when database-enforced access is needed.

This simple separation of read and write models makes complex queries and public data contracts easier to manage independently of the transactional model. It also introduces additional entity mappings and can require provider-specific SQL. Queries that compose EF entities must use a common context instance, and transactions spanning contexts require explicit coordination.

A single context with read and write UoWs can be appropriate, including when it maps both tables and views. Applications can also use their own service interfaces, LINQ projections or DTOs, and Fluent mapping in a Clean Architecture persistence layer. The choice depends on the application's complexity, existing contracts and data-access requirements.

[Units of work](./DbUow.md) · [Repositories](./DbRepo.md) · [OData](./OData.md)

## Templates and the database lifecycle

The EfCore.Boost templates embody an opinionated architecture of their own. They provide working project structures and an integrated database development workflow.

- **Simple (`boostsimple`)** provides a Model project and a Migrate project for a new or existing application.
- **Simple Solution (`boostsimplesolution`)** adds an example Web API and a Testcontainers integration-test project.

The Model project contains the EF model and units of work that expose application-facing repository access. The Migrate project contains design-time tooling, migration histories, SQL scripts, a deployment utility and seed import logic. Application projects can reference Model and use a separately executed migration process.

### Developing for multiple database providers

The templates use a shared logical model and a single Migrate project containing separate migration histories for SQL Server, PostgreSQL and MySQL. Each supported provider needs its own valid EF migrations and database SQL.

PowerShell scripts automate selecting an active provider migration history and snapshot, invoking EF Core's migration commands, generating provider-specific SQL and combining it with manually maintained SQL for views, routines and other database objects. This keeps the workflow consistent and makes deployment artifacts available for automated or DBA-managed releases.

The migration executable can create a database, apply the prepared deployment SQL and import seed data. The workflow distinguishes an initial database installation from incremental upgrades. Published migration histories must be preserved when supporting deployed databases. Editable CSV seed files make larger defaults and reference datasets easy to review and maintain alongside the deployment code.

This approach reduces duplication of migration tooling across providers and keeps runtime application startup independent of ordinary database deployment. It requires maintaining each supported provider's migration history, custom SQL and tests. Portable EF mappings can simplify support for several providers, but equivalent behavior must be verified on each engine.

### Adapting the template workflow

The generated projects are application source code. Developers can change their layout, scripts, migration tool and deployment process to fit existing infrastructure.

| Template approach | Valid alternatives |
| --- | --- |
| One Model project and one Migrate project. | An existing persistence project, a combined project or separate migrations projects for each database provider. |
| Support SQL Server, PostgreSQL and MySQL through a shared model and provider-specific artifacts. | A single-provider application, or a deliberately selected subset of providers, with provider-specific features where useful. |
| PowerShell generation of EF migrations and combined SQL deployment scripts. | Direct EF CLI commands, a CI/CD pipeline, migration bundles or another standard EF migration process. |
| A separate executable to create, migrate and seed databases. | An existing deployment service, DBA-led deployment or a controlled application-managed migration process. |
| User-editable CSV seed datasets and bulk imports. | Small model-managed seed values, an existing data import pipeline or another format suited to the data. |
| Integration tests using real database engines through Testcontainers in the Solution template. | An existing test environment or managed disposable databases that exercise the intended provider behavior. |

The library can also be integrated manually into an application with any of these arrangements. The actual provider, package versions, migration history, schema dependencies and deployment constraints determine the technical requirements.

[Using the templates](./templates/UseTheTemplate.md) · [Multi-provider migration workflow](./EfMigrationsCMD.md) · [Manual integration](./manual.md)

## AI-assisted development

The EfCore.Boost skill makes this design philosophy available to coding agents. Its instructions combine library contracts and practical implementation guidance with the preferred approaches described here.

When developers leave architectural choices open, the defaults help the agent build a consistent system and avoid having to rediscover the same design decisions. Experienced developers can specify alternative patterns, and teams can use their existing project conventions. The agent should work within those choices, explain material trade-offs where relevant and validate the resulting implementation against the installed library and intended databases.

See the [AI skills guide](./AISkills.md) for installation, usage and example prompts.
