# Boost mapping attributes

Declarations below are checked against the current .NET 10 source line. Confirm each attribute in the resolved package. All are in `EfCore.Boost.Model.Attributes` (C# allows omitting the `Attribute` suffix). The two delete attributes are nested in `EfForeignKeyAttributes`. Use `using static EfCore.Boost.Model.Attributes.EfForeignKeyAttributes;` or qualify them. Standard annotations such as `Key`, `ForeignKey`, `DatabaseGenerated`, `Column`, EF's `PrimaryKey`, `Index` and `Precision` come from .NET or EF Core.

Run `ApplyEfBoostConventions` on a model that already knows the relevant entity and property. Read [entity mapping](entity-mapping.md) for where to use each attribute. Unless a constructor is shown, the attribute is parameterless and has no configurable properties. Every column attribute targets a property and allows one instance of its own type. The class and column declarations use `Inherited = false`, while the delete attributes use inherited property usage.

## Identity, schema and behavior

| Attribute and target | Constructor and properties | Effect, usage and limits |
| --- | --- | --- |
| `DbSchema`, class | `(string schema)` or `(string schema, string table)`. Read-only `Schema` and nullable `Table`. | `[DbSchema("billing", "Invoice")]` overrides the context's schema choice and optionally the physical name. Without an explicit table argument the convention uses the CLR name. MySQL places the schema in the name prefix. Avoid repeating the common schema on every entity. |
| `ViewKey`, class | `(params string[] properties)`. Read-only `Properties`. | `[ViewKey(nameof(InvoiceId), nameof(LineNo))]` maps a view and declares its EF key. Supply stable, unique columns in order. An empty list leaves key discovery to EF. Provision the physical view separately. |
| `DbAutoUid`, property | Parameterless. | Apply `[DbAutoUid]` above `long Id` to configure a single-column PK and on-add generation. This is the design default for all new physical tables, including junctions and details. Nonnullable `int` is also supported. A different existing PK causes an error. Applying it to a composite key member can replace the composite key. For GUID keys it also applies the server default on SQL Server and PostgreSQL. MySQL requires an explicit `[DbGuid]` for a server-generated GUID default. |
| `DbGuid`, property | Parameterless. | Use `[DbGuid]` when the database must supply a default for `Guid` or `Guid?`. Configure EF key membership or a unique index separately. SQL Server uses `NEWSEQUENTIALID()`, PostgreSQL `gen_random_uuid()` and MySQL `UUID()` on the verified line. Provider defaults do not promise unpredictability. For the usual .NET-assigned GUID, initialize with `Guid.NewGuid()`. [.NET and database GUID choices](entity-mapping.md#tables-and-keys) |
| `DbDefaultCurrentUtc`, property | Parameterless. | Adds a database UTC insert default for `DateTime` or `DateTimeOffset` and their nullable forms. Use it for an explicit database-owned insert contract. For new application-owned values, set the timestamp in .NET. Verify the SQL expression, storage type and timezone handling on the provider. Updates need their own timestamp assignment. |
| `AutoIncrement`, property | `(params string[] properties)`. Read-only `Properties`. Current runtime does not use the list. | Preferred when selected operations need revision checks. Apply to one nonnullable `int Revision` (or `long` when needed). The Boost interceptor increments the tracked original value on updates. The application chooses when to compare the submitted revision with the current database value. Bulk, set-based and raw SQL updates require explicit revision handling. Use `[DbAutoUid]` for database-generated numeric keys. [Manual check examples](entity-mapping.md#optional-optimistic-concurrency) |
| `AutoIncrementConcurrency`, property | Same constructor and property as `AutoIncrement`. | Configures an EF concurrency token for every tracked update and delete. The Boost interceptor advances it on tracked updates. Use one dedicated nonnullable `int` or `long` when the developer explicitly requires this automatic enforcement. Initial zero is valid. |
| `CascadeDelete`, dependent navigation | Parameterless. | Apply `[CascadeDelete]` above the dependent navigation to opt an ordinary FK into cascade. |
| `NoCascadeDelete`, dependent navigation | Parameterless. | Explicitly restricts deletion and takes precedence over `CascadeDelete` when both are present. Choose one marker per relationship. Ownership FKs follow their own EF mapping. Inspect the final delete action. |

## Strings

These attributes add sizing and purpose facets to mapped strings. They do not change CLR nullability or validate input. An existing EF max length takes precedence in the Boost sizing pass. Different size buckets on the same property can cause a model error. SQL Server typically uses `nvarchar(n)` or `nvarchar(max)`, MySQL `varchar(n)` or `longtext`, and PostgreSQL `citext`. An EF size facet is not a physical length restriction on `citext`.

| Size attribute | EF length | Semantic alternatives with the same size |
| --- | --- | --- |
| `StrCode` | 30 | `CountryCode`, `CurrencyCode`, `LanguageCode`, `CultureCode`, `RegNo` |
| `StrShort` | 50 | `UserName`, `PhoneNumber`, `AddressPostalCode`, `AddressStreetNumber`, `AddressBuildingUnit` |
| `StrMed` | 256 | `Name`, `ExternalRef`, `Title`, `MimeType`, `AddressAdminArea`, `AddressStreetName`, `AddressCity`, `AddressRecipientName` |
| `StrLong` | 512 | `FileName`, `Email`, `SiteUrl` |
| `Text` | Unbounded | `Html`, `Editor`, `Json`, `Markdown`, `RichText` |

Use `[StrMed]` above a medium-length property such as `string? Summary`, and `[Email]` above an email property such as `string? BillingEmail`. Use a standard facet such as `[MaxLength(128)]` when that exact length is part of the contract. Choose an explicit conversion or column type when the application needs native JSON. The Boost `Json` marker maps string intent.

## Decimals

Use on `decimal` or `decimal?`. Select one intent per property. Boost preserves existing EF precision or scale and otherwise applies a 19,4 fallback to decimal properties under its conventions. The provider chooses its store type from the facets.

| Attributes | Precision, scale | Intended use |
| --- | --- | --- |
| `Money`, `Price` | 19,4 | Amounts and unit prices. Apply `[Money]` above a property such as `decimal Total`. |
| `Rate`, `Qty`, `Percentage` | 18,8 | Rates, fractional quantities and percentages. The app owns the percentage representation and rounding rules. |
| `SortRank`, `Scientific` | 38,19 | Fractional ordering and high-precision measurements. Check CLR and database ranges. |
| `Longitude`, `Latitude` | 9,6 | Decimal coordinates. Validate geographic ranges in application logic. |

## Other purpose markers

These are metadata annotations in the Boost model. Combine them with application logic or explicit EF configuration where needed.

| Attributes | Purpose and example |
| --- | --- |
| `SoftDelete`, `Tenant`, `Status`, `SoftRef` | Deletion flags, tenancy, state and loose references. Apply `[SoftDelete]` above a field such as `bool IsDeleted`. Implement query filtering, tenant authorization and FK behavior separately. |
| `CreatedUtc`, `LastChangedUtc`, `ValidFromUtc`, `ValidToUtc`, `ExpiresUtc`, `BirthDate` | Date semantics. The preferred design applies `[LastChangedUtc]` to a nonnullable `DateTime LastChangedUtc` on each new table and indexes `(LastChangedUtc, Id)` for generated numeric keys. Adapt this to the application's change-tracking strategy. These markers record purpose only. Assign timestamps explicitly on writes or configure an intentional database-owned contract. [Change timestamps and delta replication](delta-replication.md) |
| `Media`, `Hash`, `Salt`, `Encrypted`, `SigningKey` | Binary or application data intent. Apply `[Hash]` above a property such as `byte[] Digest`. Choose the storage constraint, hashing or encryption separately. |

Check the final store types, lengths, precision, default SQL, key and FK behavior on the target provider. Use [provider notes](providers.md) for portability and [troubleshooting](troubleshooting.md) for Fluent alternatives.
