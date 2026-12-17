# Supported provider differences

Verify the installed Boost, EF Core and ADO.NET provider versions before applying this matrix. Select only provider options supported by that version. [Package preflight](getting-started.md)

| Concern | SQL Server and Azure SQL | PostgreSQL | MySQL |
| --- | --- | --- | --- |
| Default schema | Real schema, commonly `dbo` when not configured. | Real schema, commonly `public` when not configured. Respect quoted identifiers. | A Boost logical schema becomes an object-name prefix, such as `billing_Invoice`. An empty logical schema leaves names unprefixed. |
| Strings | `nvarchar(n)` and `nvarchar(max)` for sized and unbounded Boost mappings. Check collation and index length. | Boost convention commonly uses `citext` for case-insensitive behavior. Verify extensions, collation, index uniqueness and any needed physical length constraint. Max length metadata alone does not bound a `citext` column. | Typically `varchar(n)` and `longtext`. Check charset, collation and index byte limits. Confirm concrete server version before using version-specific SQL. |
| Numeric key | Identity. | Identity by default. | Provider-generated `AUTO_INCREMENT` where configured. Check engine behavior for explicit replay and rollback. |
| `DbGuid` | `uniqueidentifier` with `NEWSEQUENTIALID()` on the inspected line. | `uuid` with `gen_random_uuid()` (random UUIDv4). Check version and extension availability. | `char(36)` with `UUID()` expression default on the inspected line. Check expression-default support and connector mapping. |
| UTC defaults and storage | `SYSUTCDATETIME()` and offset-aware form for `DateTimeOffset`. | Boost commonly maps DateTime to `timestamp with time zone`, normalizes tracked DateTime values on UoW saves, and sets session timezone to UTC on normal factory opens. Inspect SQL defaults and returned values for the actual configured type and session. | UTC session configuration plus a `UTC_TIMESTAMP(6)` insert default where supported. Test offset round trips and fractional precision. |
| Bulk replay | `SqlBulkCopy` and explicit identity preservation if requested. | Binary `COPY` with sequence adjustment. Inspect both rows and the next generated identity. | Batched INSERT. InnoDB advances `AUTO_INCREMENT` for larger explicit IDs. Verify both generated-key continuity and the rollback boundary. |

SQL Server/Azure and PostgreSQL use real routine/view schemas. MySQL expects prefixed object names where a Boost schema is configured. Create provider-specific routines and views with matching identifiers and contracts. [Routine examples](routines-and-views.md)

Check exact generated DDL for each active provider, including required and optional FK delete actions. SQL Server can reject multiple cascading paths. Required and optional relationships can behave differently in EF's tracked graph even when neither cascades in the database. For an app enforcing cross-provider behavior, test string comparisons, indexed lengths, money precision, version conflicts, generated values, and transaction behavior on each supported deployment target.

Other EF providers may exist in an application. A `DatabaseType` enum value alone does not establish Boost factory, mapping, routine, bulk or migration support. Verify a concrete supported path before claiming portability. [Current provider packages](getting-started.md#current-framework-and-providers)

## String comparison and collations

For a new database with no application-specific comparison or locale preference, follow Boost's template defaults for Unicode text and case-insensitive, accent-sensitive comparisons. The goal is to match `A` with `a` while distinguishing `a` from `á`.

- SQL Server: prefer `Latin1_General_100_CI_AS_SC_UTF8` where available, with a supported case-insensitive, accent-sensitive fallback. The templates use `Icelandic_100_CI_AS` and `Latin1_General_100_CI_AS` as fallbacks. Boost's usual `nvarchar` mappings remain Unicode.
- MySQL: prefer `utf8mb4` with `utf8mb4_0900_as_ci` on compatible MySQL versions. Choose a supported equivalent for earlier versions or MariaDB and test its comparison rules.
- PostgreSQL: prefer UTF-8 and an ICU locale appropriate to the application, using `en-US` as in the templates when the developer has no preference. Boost's `citext` convention supplies case-insensitive comparisons where applied. Ensure its extension exists in the application database.

Follow the application's language, case, accent and uniqueness requirements when different. Preserve the established collation of an existing database unless a change is requested. Verify actual case and accent comparisons, ordering, unique indexes and character lengths on every intended engine, especially before changing an existing comparison contract. [Database creation](database-lifecycle.md#deployment-handoff)
