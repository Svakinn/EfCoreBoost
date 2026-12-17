# Entity mapping

## Design portable tables

Confirm the intended providers and versions. Use a shared model that expresses keys, relationships, nullability, string length, numeric precision, defaults and delete behavior through Boost attributes or standard EF Core configuration. Compare the effective model and generated DDL for each target. The same rules can use different physical types, object names and migration SQL. [Provider differences](providers.md) · [Database lifecycle](database-lifecycle.md)

For new writes, assign ordinary stored values in .NET. Set dates such as `LastChanged` or `CreatedAt` from the application's UTC clock. Use database generation for database-assigned IDs and shared allocation or coordination, such as a sequence or a database-backed semaphore. An explicit database-owned timestamp contract can use `[DbDefaultCurrentUtc]` for its insert default. Preserve existing generation behavior during a mapping-only refactor. [Attribute contracts](attributes.md) · [Change timestamps](delta-replication.md)

Keep native type names, raw default and computed SQL, provider-specific identity or sequence options, and native concurrency tokens out of shared configuration by default. Use a Boost string attribute or an explicit maximum length for a bounded string and `[Money]` when its precision fits the amount. When a feature needs provider-specific configuration or migration SQL, isolate it and document the behavior every supported target must preserve. [Provider differences](providers.md)

## Fluent mapping for entities used as DTOs

When the user specifically requests Clean Architecture with entity classes that double as DTOs, keep EF Core and Boost persistence references and attributes out of the shared model project. Put the mappings in the persistence context's `OnModelCreating`. If the project already uses `IEntityTypeConfiguration<T>` classes, apply them from `OnModelCreating` before calling `ApplyEfBoostConventions`.

Use the Boost Fluent equivalent for the same intent, such as `HasDbAutoUid()` for a generated numeric key, `HasStrMed()` for a medium-length string, `HasPurposeMoney()` for a monetary amount, `HasDbGuid()` for a database-generated GUID default and `HasDbSchema(schema, table)` for an explicit schema and table name. Use standard EF Fluent configuration for features such as indexes, composite keys and relationships. Keep the API's serialization and input binding contract when moving persistence mappings, including which identifiers it exposes.

In the shared model project, an invoice that clients address by `PublicId` can use this type:

```csharp
namespace Billing.Model;

public sealed class Invoice
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public required string Description { get; set; }
    public decimal Total { get; set; }
    public required DateTime LastChanged { get; set; }
}
```

Apply the mapping in the persistence project:

```csharp
using Billing.Model;
using EfCore.Boost.Model;
using Microsoft.EntityFrameworkCore;

namespace Billing.Persistence;

public sealed class InvoiceContext(DbContextOptions<InvoiceContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.Property(x => x.Id).HasDbAutoUid();
            entity.Property(x => x.Description).HasStrMed();
            entity.Property(x => x.Total).HasPurposeMoney();
            entity.Property(x => x.PublicId).ValueGeneratedNever();
            entity.HasIndex(x => x.PublicId).IsUnique();
            entity.Property(x => x.LastChanged).HasPurposeLastChangedUtc();
            entity.HasIndex(x => new { x.LastChanged, x.Id });
        });
        modelBuilder.ApplyEfBoostConventions(this, "billing");
    }
}
```

When converting an existing mapping, compare the effective model and migration SQL before and after. Verify provider-specific defaults, schema and object names, keys, generation and delete behavior. Check interceptor behavior separately when the mapping depends on it. [Schema equivalence](review-checklist.md#verify-schema-equivalence)

## Tables and keys

The table context discovers physical table types through `DbSet<T>`, table relationships or explicit registration. The preferred separate view context discovers the flat view models. Call `modelBuilder.ApplyEfBoostConventions(this, defaultSchema)` in each context after registering its entity types and any Boost Fluent intent. Inspect each effective model after local overrides. [Table and view contexts](context-and-di.md#table-and-view-contexts) · [Context example](../assets/billing/BillingContext.cs.txt)

- **EfCore.Boost design convention.** Set the logical schema once on the context. Give every new physical table a generated `long Id` primary key using `[DbAutoUid]`, including junction, association, master-detail and lookup tables. Use matching `long` foreign keys. Keep business keys and unique combinations as explicit `[Index(..., IsUnique = true)]` declarations. A composite or assigned primary key needs a concrete justification, such as an existing schema or a demonstrated storage or query benefit.
- **Change timestamp.** Give each new physical table a nonnullable UTC `DateTime LastChanged`. Use `[LastChangedUtc]` or `HasPurposeLastChangedUtc()` to express its purpose, and stamp it explicitly on every insert and update. Use `(LastChanged, Id)` for the standard delta index. For key exceptions, follow `LastChanged` with the entire key in member order. [Change timestamps and delta replication](delta-replication.md)
- **Public and distributed identifiers.** For an entity requiring independent external API identification, cross-system references or distributed identity, add a stable `Guid PublicId` initialized with `Guid.NewGuid()` and a unique index. Keep the numeric primary key and foreign keys for relationships within the database. Preserve `PublicId` across imports and systems that share the same identity. The [billing example](../assets/billing/Entities.cs.txt) gives `Invoice` a public ID and identifies `InvoiceLine` within its invoice. Apply authorization and tenancy or ownership checks for public lookups.
- If the primary key itself must be a GUID, use `public Guid Id { get; set; } = Guid.NewGuid();` with standard `[DatabaseGenerated(DatabaseGeneratedOption.None)]` so EF treats the value as app-assigned. EF discovers `Id` as the key. Use `[DbGuid]` only when a database default is required. For a database-generated GUID primary key, pair it with `[Key]` and verify the provider DDL. [Attribute contracts](attributes.md) · [Provider defaults](providers.md)
- **Single-column keys.** `[DbAutoUid]` declares the key and configures database generation for the usual numeric `Id`. For another explicit single-column key, put `[Key]` on the property. EF can also discover `Id` or `<Type>Id` by convention and infer on-add generation for single-column numeric and GUID keys. Set `[DatabaseGenerated(DatabaseGeneratedOption.None)]` or `ValueGeneratedNever()` when the application assigns a key that EF would otherwise generate.
- Use standard `[Column("physical_name")]` for an explicit column name. Prefer Boost's `[DbSchema("schema", "physical_table")]` for explicit object names across providers. A mapping renaming an entity class or changing the default schema can change a database object's name.

Independent row identities simplify foreign keys, generic repository lookups, auditing, incremental replication and future schema evolution. A business code or relationship can change without replacing the row's identity, and additional tables can reference an association through a single numeric FK. The same `(LastChanged, Id)` index and cursor can serve different tables.

The convention adds storage and write costs. A `long Id` adds an eight-byte value plus primary-key index storage, and a unique business constraint usually needs a separate index. Every maintained timestamp index adds storage and index maintenance on updates. Depending on the engine and workload, a business-key lookup may also require another index lookup. A composite primary key can be more compact or suit a specific access pattern when its members are stable and the table has few other dependencies. Choose such exceptions deliberately, and keep deployed primary keys intact during schema-preserving refactors.

### Secondary indexes

Put each intentional secondary index on its own line above the table class using EF Core `[Index]` with `nameof` and the properties in index order. Use `IsUnique = true` when uniqueness is a data invariant. Rely on the unique index backing the primary key for lookups on the key itself. The billing `Invoice` shows unique indexes alongside a property-level `[DbAutoUid]` key. [Invoice example](../assets/billing/Entities.cs.txt)

When switching to Fluent mapping, express the same key and indexes with builder calls. Replace `[Index(nameof(PublicId), IsUnique = true)]` with `entity.HasIndex(row => row.PublicId).IsUnique()`. Replace `[DbAutoUid]` on a generated numeric `Id` with `entity.Property(row => row.Id).HasDbAutoUid()`. Call `ApplyEfBoostConventions` after registering the Fluent mappings. [Fluent mapping example](#fluent-mapping-for-entities-used-as-dtos)

In an attribute-based model, use Fluent configuration for index features such as filters. Review nullable unique indexes, collations, check constraints and provider-specific facets against each target. When moving an existing index declaration, compare the effective model and DDL to preserve its name, columns, ordering, uniqueness and provider-specific options. [Schema equivalence](review-checklist.md#verify-schema-equivalence)

### Composite keys

Reserve composite primary keys on physical tables for deliberate exceptions, such as preserving a deployed key or a demonstrated benefit from a compact natural key. Document the reason. Use the class-level EF Core `[PrimaryKey]` attribute and list its members in key order. Use `HasKey` with the same member order on EF versions without the attribute or when Fluent configuration is needed. Omit property-level `[Key]` on composite key members. Decide whether each member is assigned or generated separately.

Place `[PrimaryKey]` and `[DbSchema]` on separate lines above the class. Put column attributes above the property. Compatible column attributes, such as `[StrCode, Column(Order = 1)]`, can share a line.

Where a new table also needs explicit column layout, use `[Column(Order = 0)]`, `[Column(Order = 1)]` and so on. The `[PrimaryKey]` argument list controls the order in the key constraint. `Column.Order` controls column placement in the table definition. [EF Core primary key attribute](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.primarykeyattribute?view=efcore-10.0) · [EF Core column order](https://learn.microsoft.com/en-us/ef/core/modeling/relational/columns#column-order)

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[PrimaryKey(nameof(Id), nameof(IdStr))]
[Index(nameof(LastChanged), nameof(Id), nameof(IdStr))]
[DbSchema("billing", "CustomerTransactions")]
public sealed class CustomerTransaction
{
    [Column(Order = 0)]
    public long Id { get; set; }

    [StrCode, Column(Order = 1)]
    public required string IdStr { get; set; }

    [LastChangedUtc]
    public required DateTime LastChanged { get; set; }
}
```

The example represents an existing composite-key contract. Verify member order in `FindPrimaryKey().Properties` and in the generated primary key constraint. Match composite FK property order to the principal key's order. For views, declare the ordered EF key with `[ViewKey]` based on the result's row granularity. [Keyed views](routines-and-views.md#keyed-view)

## One-to-many relationships

For a simple master-detail relationship, declare the collection on the principal, the FK scalar on the dependent, and standard `[ForeignKey(nameof(ParentId))]` on the dependent navigation. Match the FK scalar's type to the principal key. The nonnullable `long ParentId` makes the relationship required. The nullable `Catalog` navigation can represent an unloaded principal. Use `long?` for an optional relationship to a `long` key. EF usually creates an index on an FK by convention. Declare a class-level `[Index]` when the FK index is part of the explicit table design.

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[Index(nameof(LastChanged), nameof(Id))]
public sealed class Catalog
{
    [DbAutoUid]
    public long Id { get; set; }

    [Name]
    public required string Name { get; set; }

    [LastChangedUtc]
    public required DateTime LastChanged { get; set; }

    public ICollection<CatalogItem> Items { get; set; } = [];
}

[Index(nameof(ParentId))]
[Index(nameof(LastChanged), nameof(Id))]
public sealed class CatalogItem
{
    [DbAutoUid]
    public long Id { get; set; }
    public long ParentId { get; set; }

    [StrMed]
    public string? Summary { get; set; }

    [LastChangedUtc]
    public required DateTime LastChanged { get; set; }

    [ForeignKey(nameof(ParentId))]
    public Catalog? Catalog { get; set; }
}
```

Use focused Fluent configuration for relationships that need composite FKs, alternate principal keys or other settings that the annotations do not cover. If moving a relationship out of `OnModelCreating`, preserve the principal key, FK column names and order, requiredness, index, constraint name and delete behavior. Remove the equivalent Fluent relationship configuration and inspect the model for shadow FKs or duplicate relationships.

Ordinary relationships default to restriction under Boost. Place `[CascadeDelete]` on the dependent-to-principal navigation only when the relationship requires it. Use `[NoCascadeDelete]` there for explicit restriction. Choose one marker per relationship. With no marker, Boost preserves explicit EF Fluent delete behavior. Ownership retains EF's ownership behavior. Verify both the FK DDL and behavior with tracked dependents. EF may set a nullable FK to null when the principal is removed.

## Association and junction tables

Map many-to-many associations as explicit entity types, even when the relationship has no other business fields. Give the association its own generated `long Id` and indexed `LastChanged`. Declare an explicit unique index over the business combination when only one such association is allowed. If the domain allows multiple occurrences, use the actual uniqueness rule, including any necessary discriminator. Add indexes for reverse lookups and other access patterns as needed. Register the association in the context and use its two FK relationships. If using EF skip navigations, configure them to use that same join entity.

For a rental that can include each piece of equipment once, use this mapping. `Rental` and `Equipment` are ordinary mapped entities with generated `long Id` keys and their own indexed `LastChanged`.

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[Index(nameof(RentalId), nameof(EquipmentId), IsUnique = true)]
[Index(nameof(EquipmentId))]
[Index(nameof(LastChanged), nameof(Id))]
public sealed class RentalItem
{
    [DbAutoUid]
    public long Id { get; set; }

    public long RentalId { get; set; }
    public long EquipmentId { get; set; }

    [LastChangedUtc]
    public required DateTime LastChanged { get; set; }

    [ForeignKey(nameof(RentalId))]
    public Rental? Rental { get; set; }
    [ForeignKey(nameof(EquipmentId))]
    public Equipment? Equipment { get; set; }
}
```

The unique `(RentalId, EquipmentId)` index also supports lookups by `RentalId`. The separate `EquipmentId` index supports the reverse lookup. `RentalItem.Id` identifies the individual association for updates, audits, foreign keys and replication. Stamp `LastChanged` when adding or updating the association, and include its removal in the deletion strategy when replicating. [Delta replication](delta-replication.md#polling-and-deletes)

## Value mappings

- Choose a semantic string attribute when the purpose fits, such as `[Name]` for a name or `[SiteUrl]` for a URL. For ordinary medium-length strings, prefer `[StrMed]` (256 in EF metadata) over inventing an exact limit such as 128. Use an exact length when the application or schema requires one. During a schema-preserving refactor, retain an existing 128-character facet even if a size preset would suit a new model. [Attributes](attributes.md)
- Choose deliberate lengths for indexed or externally supplied values. A length facet does not guarantee database enforcement on PostgreSQL `citext`. Some Boost UoW saves also truncate tracked strings at mapped lengths. Validate before saving when excess length should be rejected. For a PostgreSQL database guarantee on `"Number"`, a provider-specific check such as `char_length("Number"::text) <= 50` can enforce the bound. Confirm the SQL uses the actual physical column name. [Data access](data-access.md)
- Use `decimal` with explicit money, quantity, percentage or precision intent. Check scale and rounding in storage, calculations and serialization. A standard `[Precision]` works when the Boost preset does not fit. Confirm actual provider column type and nullability.

## Optional optimistic concurrency

Add a revision column only when a concrete operation needs stale-write protection or the existing schema requires it. A long-lived edit form is a typical case. Preserve existing token behavior during a refactor and inspect `IsConcurrencyToken` in the effective model, even when the DDL is unchanged.

- **Selected operations.** Prefer `[AutoIncrement]` on a single `long Revision` property. The Boost interceptor advances it on tracked updates and the application chooses where to check the revision. Send the value read when the editor opens back with the save request. Use an atomic conditional write and handle a stale or missing row through the application's normal conflict flow.
- **Automatic EF checks.** Use `[AutoIncrementConcurrency]` on one nonnullable `int` or `long` when every tracked `SaveChanges` update and delete for the entity should check the original token. EF applies the check as part of the model and throws `DbUpdateConcurrencyException` on a mismatch. For detached edits, use the token the client originally read as EF's original value. Set-based, bulk and raw SQL writes need explicit version handling. Initial zero is valid in either Boost mode. [EF concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)

Both Boost modes use `AutoIncrementConcurrencyInterceptor` for tracked updates. Register it when supplying your own context options. The Fluent equivalents `HasAutoIncrement()` and `HasAutoIncrementConcurrency()` set the model annotations used by the interceptor. Verify the revision behavior on tracked updates. [Context and interceptors](context-and-di.md)

For a manual check, start with an authorized query from the write UoW. In this example the predicate checks the expected revision and advances it in the same statement as the edit.

```csharp
var changedAt = DateTime.UtcNow;
var affected = await authorizedEntries
    .Where(entry => entry.Id == id && entry.Revision == expectedRevision)
    .ExecuteUpdateAsync(update => update
        .SetProperty(entry => entry.Title, title)
        .SetProperty(entry => entry.LastChanged, changedAt)
        .SetProperty(entry => entry.Revision, entry => entry.Revision + 1), ct);
```

A result of one row means the edit succeeded. Zero means the row was unavailable or its revision changed. A separate read-and-compare leaves a race before a later save. `ExecuteUpdateAsync` runs immediately and bypasses change tracking and save interceptors, so advance the revision explicitly. Check provider translation and reload any tracked copy before using it again. [EF set-based concurrency control](https://learn.microsoft.com/en-us/ef/core/saving/execute-insert-update-delete#concurrency-control-and-rows-affected)

Every write that can invalidate an edit must advance the revision. The Boost interceptor increments from the tracked original value. Concurrent unchecked writes can therefore save the same next revision. When such writes are possible, increment the stored value atomically in the update or serialize those writers.

The billing sample gives every physical table an independent generated `long Id` and an indexed UTC change timestamp. Unique indexes preserve invoice numbers, product codes and `(InvoiceId, LineNo)`. It demonstrates app-assigned public GUIDs, annotated relationships and stable single-column and composite view keys. [Billing entities](../assets/billing/Entities.cs.txt) · [View SQL and rules](routines-and-views.md) · [Schema-equivalence procedure](review-checklist.md)
