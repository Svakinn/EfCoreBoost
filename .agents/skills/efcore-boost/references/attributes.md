# Boost mapping attributes

Declarations below are checked against the .NET 10 source line. Confirm each attribute in the installed package before using it, especially on older releases. All are in `EfCore.Boost.Model.Attributes` (C# allows omitting the `Attribute` suffix). The two delete attributes are nested in `EfForeignKeyAttributes`. Use `using static EfCore.Boost.Model.Attributes.EfForeignKeyAttributes;` or qualify them. Standard annotations such as `Key`, `ForeignKey`, `DatabaseGenerated`, `Column`, EF's `PrimaryKey`, `Index` and `Precision` come from .NET or EF Core.

Run `ApplyEfBoostConventions` on a model that already knows the relevant entity and property. Read [entity mapping](entity-mapping.md) for where to use each attribute. Unless a constructor is shown, the attribute is parameterless and has no configurable properties. Every column attribute targets a property and allows one instance of its own type. The class and column declarations use `Inherited = false`, while the delete attributes use inherited property usage.

## Identity, schema and behavior

| Attribute and target | Constructor and properties | Effect, usage and limits |
| --- | --- | --- |
| `DbSchema`, class | `(string schema)` or `(string schema, string table)`. Read-only `Schema` and nullable `Table`. | `[DbSchema("billing", "Invoice")]` overrides the context's schema choice and optionally the physical name. Without an explicit table argument the convention uses the CLR name. MySQL places the schema in the name prefix. Avoid repeating the common schema on every entity. |
| `ViewKey`, class | `(params string[] properties)`. Read-only `Properties`. | `[ViewKey(nameof(InvoiceId), nameof(LineNo))]` maps a view and declares its EF key. Supply stable, unique columns in order. An empty list leaves key discovery to EF. Provision the physical view separately. |
| `DbAutoUid`, property | Parameterless. | `[DbAutoUid] public long Id { get; set; }` sets a single-column PK and on-add generation. Prefer `long` for most new internal keys. Nonnullable `int` is also supported. A different existing PK causes an error. Applying it to a composite key member can replace the composite key. Existing GUID behavior varies by release and provider. |
| `DbGuid`, property | Parameterless. | Use `[DbGuid]` when the database must supply a default for `Guid` or `Guid?`. Configure EF key membership or a unique index separately. SQL Server uses `NEWSEQUENTIALID()`, PostgreSQL `gen_random_uuid()` and MySQL `UUID()` on the verified line. Provider defaults do not promise unpredictability. For the usual .NET-assigned GUID, initialize with `Guid.NewGuid()`. [.NET and database GUID choices](entity-mapping.md#tables-and-keys) |
| `DbDefaultCurrentUtc`, property | Parameterless. | `[DbDefaultCurrentUtc] public DateTime CreatedAt { get; set; }` adds on-insert generation for `DateTime` or `DateTimeOffset` and their nullable forms. Verify the SQL expression, storage type and timezone handling on the provider. An insert default does not update a last-modified timestamp. |
| `AutoIncrementConcurrency`, property | `(params string[] properties)`. Read-only `Properties`. Current runtime does not use the list. | Use only for an explicit optimistic concurrency requirement. `[AutoIncrementConcurrency] public int Version { get; set; }` configures one dedicated EF token that the Boost interceptor advances on tracked updates. Use a nonnullable `int` or `long`. Initial zero is valid. |
| `AutoIncrement`, property | Same constructor and property as `AutoIncrementConcurrency`. | `[AutoIncrement] public long Revision { get; set; }` advances a tracked counter via the same interceptor. EF concurrency checking requires separate configuration. Use `[DbAutoUid]` for database-generated numeric keys. |
| `CascadeDelete`, dependent navigation | Parameterless. | `[CascadeDelete] public Invoice Invoice { get; set; } = null!;` opts an ordinary FK into cascade. Apply it to the dependent navigation, not the principal collection or scalar FK. |
| `NoCascadeDelete`, dependent navigation | Parameterless. | Newer builds apply restriction explicitly and give it precedence when both markers exist. Older builds already default ordinary FKs to restriction but may ignore the marker. Ownership FKs follow their own EF mapping. Inspect the final delete action. |

## Strings

These attributes add sizing and purpose facets to mapped strings. They do not change CLR nullability or validate input. An existing EF max length takes precedence in the Boost sizing pass. Different size buckets on the same property can cause a model error. SQL Server typically uses `nvarchar(n)` or `nvarchar(max)`, MySQL `varchar(n)` or `longtext`, and PostgreSQL `citext`. An EF size facet is not a physical length restriction on `citext`.

| Size attribute | EF length | Semantic alternatives with the same size |
| --- | --- | --- |
| `StrCode` | 30 | `CountryCode`, `CurrencyCode`, `LanguageCode`, `CultureCode`, `RegNo` |
| `StrShort` | 50 | `UserName`, `PhoneNumber`, `AddressPostalCode`, `AddressStreetNumber`, `AddressBuildingUnit` |
| `StrMed` | 256 | `Name`, `ExternalRef`, `Title`, `MimeType`, `AddressAdminArea`, `AddressStreetName`, `AddressCity`, `AddressRecipientName` |
| `StrLong` | 512 | `FileName`, `Email`, `SiteUrl` |
| `Text` | Unbounded | `Html`, `Editor`, `Json`, `Markdown`, `RichText` |

Examples include `[StrMed] public string? Summary { get; set; }` for an ordinary medium-length string and `[Email] public string? BillingEmail { get; set; }` for an email address. Use a standard facet such as `[MaxLength(128)]` when that exact length is part of the contract. Choose an explicit conversion or column type when the application needs native JSON. The Boost `Json` marker maps string intent.

## Decimals

Use on `decimal` or `decimal?`. Select one intent per property. Boost preserves existing EF precision or scale and otherwise applies a 19,4 fallback to decimal properties under its conventions. The provider chooses its store type from the facets.

| Attributes | Precision, scale | Intended use |
| --- | --- | --- |
| `Money`, `Price` | 19,4 | Amounts and unit prices. Example `[Money] public decimal Total { get; set; }`. |
| `Rate`, `Qty`, `Percentage` | 18,8 | Rates, fractional quantities and percentages. The app owns the percentage representation and rounding rules. |
| `SortRank`, `Scientific` | 38,19 | Fractional ordering and high-precision measurements. Check CLR and database ranges. |
| `Longitude`, `Latitude` | 9,6 | Decimal coordinates. Validate geographic ranges in application logic. |

## Other purpose markers

These are metadata annotations in the Boost model. Combine them with application logic or explicit EF configuration where needed.

| Attributes | Purpose and example |
| --- | --- |
| `SoftDelete`, `Tenant`, `Status`, `SoftRef` | Deletion flags, tenancy, state and loose references. `[SoftDelete] public bool IsDeleted { get; set; }` identifies the field. Implement query filtering, tenant authorization and FK behavior separately. |
| `CreatedUtc`, `LastChangedUtc`, `ValidFromUtc`, `ValidToUtc`, `ExpiresUtc`, `BirthDate` | Date semantics. `[LastChangedUtc] public DateTime UpdatedAt { get; set; }` describes purpose. Assign values or configure database defaults explicitly. |
| `Media`, `Hash`, `Salt`, `Encrypted`, `SigningKey` | Binary or application data intent. `[Hash] public byte[] Digest { get; set; } = [];` documents its role. Choose the storage constraint, hashing or encryption separately. |

Check the final store types, lengths, precision, default SQL, key and FK behavior on the target provider. Use [provider notes](providers.md) for portability and [troubleshooting](troubleshooting.md) for Fluent alternatives.
