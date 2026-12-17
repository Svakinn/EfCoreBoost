# Entity mapping

## Design portable tables

Confirm the intended providers and versions. Use a shared model that expresses keys, relationships, nullability, string length, numeric precision, defaults and delete behavior through Boost attributes or standard EF Core configuration. Apply the design defaults below when these choices are open. Follow the application's chosen key, timestamp and mapping conventions, including deliberate provider-specific mappings. Compare the effective model and generated DDL for each target. The same rules can use different physical types, object names and migration SQL. [Provider differences](providers.md) · [Database lifecycle](database-lifecycle.md)

For new writes, assign ordinary stored values in .NET. Set current timestamps such as `LastChangedUtc` or `CreatedUtc` from the application's UTC clock. Use database generation for database-assigned IDs and shared allocation or coordination, such as a sequence or a database-backed semaphore. An explicit database-owned timestamp contract can use `[DbDefaultCurrentUtc]` for its insert default. Preserve existing generation behavior during a mapping-only refactor. [Attribute contracts](attributes.md) · [Change timestamps](delta-replication.md)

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
    public required DateTime LastChangedUtc { get; set; }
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
            entity.Property(x => x.LastChangedUtc).HasPurposeLastChangedUtc();
            entity.HasIndex(x => new { x.LastChangedUtc, x.Id });
        });
        modelBuilder.ApplyEfBoostConventions(this, "billing");
    }
}
```

When converting an existing mapping, compare the effective model and migration SQL before and after. Verify provider-specific defaults, schema and object names, keys, generation and delete behavior. Check interceptor behavior separately when the mapping depends on it. [Schema equivalence](review-checklist.md#verify-schema-equivalence)

## Tables and keys

The table context discovers physical table types through `DbSet<T>`, table relationships or explicit registration. The preferred separate view context discovers the flat view models. Call `modelBuilder.ApplyEfBoostConventions(this, defaultSchema)` in each context after registering its entity types and any Boost Fluent intent. Inspect each effective model after local overrides. [Table and view contexts](context-and-di.md#table-and-view-contexts) · [Context example](../assets/billing/BillingContext.cs.txt)

- **Preferred EfCore.Boost design.** Set the logical schema once on the context. Prefer a generated `long Id` primary key using `[DbAutoUid]` for every new physical table, including junction, association, master-detail and lookup tables. Use matching `long` foreign keys. Keep business keys and unique combinations as explicit unique indexes. Composite, GUID and assigned keys are valid alternatives when chosen by the developer or used by the existing schema.
- **Change timestamp.** Prefer a nonnullable UTC `DateTime LastChangedUtc` on every new physical table, following the application's change-tracking strategy where it differs. Use `[LastChangedUtc]` or `HasPurposeLastChangedUtc()` to express its purpose, and stamp it explicitly on every insert and update when using application-owned timestamps. Use `(LastChangedUtc, Id)` for the standard delta index. For other keys, follow `LastChangedUtc` with the entire key in member order. [Change timestamps and delta replication](delta-replication.md)
- **Public and distributed identifiers.** For an entity requiring independent external API identification, cross-system references or distributed identity, add a stable `Guid PublicId` initialized with `Guid.NewGuid()` and a unique index. Keep the numeric primary key and foreign keys for relationships within the database. Preserve `PublicId` across imports and systems that share the same identity. The [billing example](../assets/billing/Entities.cs.txt) gives `Invoice` a public ID and identifies `InvoiceLine` within its invoice. Apply authorization and tenancy or ownership checks for public lookups.
- If the primary key itself must be a GUID, use `public Guid Id { get; set; } = Guid.NewGuid();` with standard `[DatabaseGenerated(DatabaseGeneratedOption.None)]` so EF treats the value as app-assigned. EF discovers `Id` as the key. Use `[DbGuid]` only when a database default is required. For a database-generated GUID primary key, pair it with `[Key]` and verify the provider DDL. [Attribute contracts](attributes.md) · [Provider defaults](providers.md)
- **Single-column keys.** `[DbAutoUid]` declares the key and configures database generation for the usual numeric `Id`. For another explicit single-column key, put `[Key]` on the property. EF can also discover `Id` or `<Type>Id` by convention and infer on-add generation for single-column numeric and GUID keys. Set `[DatabaseGenerated(DatabaseGeneratedOption.None)]` or `ValueGeneratedNever()` when the application assigns a key that EF would otherwise generate.
- Use standard `[Column("physical_name")]` for an explicit column name. Prefer Boost's `[DbSchema("schema", "physical_table")]` for explicit object names across providers. A mapping renaming an entity class or changing the default schema can change a database object's name.

Independent row identities simplify foreign keys, generic repository lookups, auditing, incremental replication and future schema evolution. A business code or relationship can change without replacing the row's identity, and additional tables can reference an association through a single numeric FK. The same `(LastChangedUtc, Id)` index and cursor can serve different tables.

The convention adds storage and write costs. A `long Id` adds an eight-byte value plus primary-key index storage, and a unique business constraint usually needs a separate index. Every maintained timestamp index adds storage and index maintenance on updates. Depending on the engine and workload, a business-key lookup may also require another index lookup. A composite primary key can be more compact or suit a specific access pattern when its members are stable and the table has few other dependencies. Consider these trade-offs when the key design is open, and keep deployed primary keys intact during schema-preserving refactors.

### Secondary indexes

Put each intentional secondary index on its own line above the table class using EF Core `[Index]` with `nameof` and the properties in index order. Use `IsUnique = true` when uniqueness is a data invariant. Rely on the unique index backing the primary key for lookups on the key itself. The billing `Invoice` shows unique indexes alongside a property-level `[DbAutoUid]` key. [Invoice example](../assets/billing/Entities.cs.txt)

When switching to Fluent mapping, express the same key and indexes with builder calls. Replace `[Index(nameof(PublicId), IsUnique = true)]` with `entity.HasIndex(row => row.PublicId).IsUnique()`. Replace `[DbAutoUid]` on a generated numeric `Id` with `entity.Property(row => row.Id).HasDbAutoUid()`. Call `ApplyEfBoostConventions` after registering the Fluent mappings. [Fluent mapping example](#fluent-mapping-for-entities-used-as-dtos)

In an attribute-based model, use Fluent configuration for index features such as filters. Review nullable unique indexes, collations, check constraints and provider-specific facets against each target. When moving an existing index declaration, compare the effective model and DDL to preserve its name, columns, ordering, uniqueness and provider-specific options. [Schema equivalence](review-checklist.md#verify-schema-equivalence)

### Composite keys

Composite primary keys on physical tables are supported alternatives to the preferred generated numeric key. Use the class-level EF Core `[PrimaryKey]` attribute and list its members in key order. Use `HasKey` with the same member order on EF versions without the attribute or when Fluent configuration is preferred. Omit property-level `[Key]` on composite key members. Decide whether each member is assigned or generated separately.

Place `[PrimaryKey]` and `[DbSchema]` on separate lines above the class. Put column attributes above the property. Compatible column attributes, such as `[StrCode, Column(Order = 1)]`, can share a line.

Where a new table also needs explicit column layout, use `[Column(Order = 0)]`, `[Column(Order = 1)]` and so on. The `[PrimaryKey]` argument list controls the order in the key constraint. `Column.Order` controls column placement in the table definition. [EF Core primary key attribute](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.primarykeyattribute?view=efcore-10.0) · [EF Core column order](https://learn.microsoft.com/en-us/ef/core/modeling/relational/columns#column-order)

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[PrimaryKey(nameof(Id), nameof(IdStr))]
[Index(nameof(LastChangedUtc), nameof(Id), nameof(IdStr))]
[DbSchema("billing", "CustomerTransactions")]
public sealed class CustomerTransaction
{
    [Column(Order = 0)]
    public long Id { get; set; }

    [StrCode, Column(Order = 1)]
    public required string IdStr { get; set; }

    [LastChangedUtc]
    public required DateTime LastChangedUtc { get; set; }
}
```

The example represents a deliberate composite-key contract. Verify member order in `FindPrimaryKey().Properties` and in the generated primary key constraint. Match composite FK property order to the principal key's order. For views, declare the ordered EF key with `[ViewKey]` based on the result's row granularity. [Keyed views](routines-and-views.md#keyed-view)

## One-to-many relationships

For a simple master-detail relationship, declare the collection on the principal, the FK scalar on the dependent, and standard `[ForeignKey(nameof(ParentId))]` on the dependent navigation. Match the FK scalar's type to the principal key. The nonnullable `long ParentId` makes the relationship required. The nullable `Catalog` navigation can represent an unloaded principal. Use `long?` for an optional relationship to a `long` key. EF usually creates an index on an FK by convention. Declare a class-level `[Index]` when the FK index is part of the explicit table design.

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[Index(nameof(LastChangedUtc), nameof(Id))]
public sealed class Catalog
{
    [DbAutoUid]
    public long Id { get; set; }

    [Name]
    public required string Name { get; set; }

    [LastChangedUtc]
    public required DateTime LastChangedUtc { get; set; }

    public ICollection<CatalogItem> Items { get; set; } = [];
}

[Index(nameof(ParentId))]
[Index(nameof(LastChangedUtc), nameof(Id))]
public sealed class CatalogItem
{
    [DbAutoUid]
    public long Id { get; set; }
    public long ParentId { get; set; }

    [StrMed]
    public string? Summary { get; set; }

    [LastChangedUtc]
    public required DateTime LastChangedUtc { get; set; }

    [ForeignKey(nameof(ParentId))]
    public Catalog? Catalog { get; set; }
}
```

Use focused Fluent configuration for relationships that need composite FKs, alternate principal keys or other settings that the annotations do not cover. If moving a relationship out of `OnModelCreating`, preserve the principal key, FK column names and order, requiredness, index, constraint name and delete behavior. Remove the equivalent Fluent relationship configuration and inspect the model for shadow FKs or duplicate relationships.

Ordinary relationships default to restriction under Boost. Place `[CascadeDelete]` on the dependent-to-principal navigation only when the relationship requires it. Use `[NoCascadeDelete]` there for explicit restriction. Choose one marker per relationship. With no marker, Boost preserves explicit EF Fluent delete behavior. Ownership retains EF's ownership behavior. Verify both the FK DDL and behavior with tracked dependents. EF may set a nullable FK to null when the principal is removed.

## Association and junction tables

Prefer explicit entity types for many-to-many associations, even when the relationship has no other business fields. In the preferred design, give the association its own generated `long Id` and indexed `LastChangedUtc`. Respect the application's chosen join strategy. Enforce uniqueness over the business combination when only one such association is allowed. If the domain allows multiple occurrences, use the actual uniqueness rule, including any necessary discriminator. Add indexes for reverse lookups and other access patterns as needed. Register an explicit association in the context and use its two FK relationships. If using EF skip navigations with an explicit join entity, configure them to use that same entity.

For a rental that can include each piece of equipment once, use this mapping. `Rental` and `Equipment` are ordinary mapped entities with generated `long Id` keys and their own indexed `LastChangedUtc`.

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[Index(nameof(RentalId), nameof(EquipmentId), IsUnique = true)]
[Index(nameof(EquipmentId))]
[Index(nameof(LastChangedUtc), nameof(Id))]
public sealed class RentalItem
{
    [DbAutoUid]
    public long Id { get; set; }

    public long RentalId { get; set; }
    public long EquipmentId { get; set; }

    [LastChangedUtc]
    public required DateTime LastChangedUtc { get; set; }

    [ForeignKey(nameof(RentalId))]
    public Rental? Rental { get; set; }
    [ForeignKey(nameof(EquipmentId))]
    public Equipment? Equipment { get; set; }
}
```

The unique `(RentalId, EquipmentId)` index also supports lookups by `RentalId`. The separate `EquipmentId` index supports the reverse lookup. `RentalItem.Id` identifies the individual association for updates, audits, foreign keys and replication. Stamp `LastChangedUtc` when adding or updating the association, and include its removal in the deletion strategy when replicating. [Delta replication](delta-replication.md#polling-and-deletes)

## Value mappings

- Choose a semantic string attribute when the purpose fits, such as `[Name]` for a name or `[SiteUrl]` for a URL. For ordinary medium-length strings, prefer `[StrMed]` (256 in EF metadata) over inventing an exact limit such as 128. Use an exact length when the application or schema requires one. During a schema-preserving refactor, retain an existing 128-character facet even if a size preset would suit a new model. [Attributes](attributes.md)
- Prefer Unicode storage and case-insensitive comparisons for ordinary searchable strings and identifiers in new business databases. Choose collation, sorting and accent sensitivity for the intended language, region and domain. Use case-sensitive comparison when the application requires it. Verify actual collation and uniqueness behavior on each target provider. [Provider differences](providers.md#string-comparison-and-collations)
- Choose deliberate lengths for indexed or externally supplied values. A length facet does not guarantee database enforcement on PostgreSQL `citext`. Some Boost UoW saves also truncate tracked strings at mapped lengths. Validate before saving when excess length should be rejected. For a PostgreSQL database guarantee on `"Number"`, a provider-specific check such as `char_length("Number"::text) <= 50` can enforce the bound. Confirm the SQL uses the actual physical column name. [Data access](data-access.md)
- Use `decimal` with explicit money, quantity, percentage or precision intent for exact business values. Use `float` or `double` where approximate numeric behavior is intended. Check scale and rounding in storage, calculations and serialization. A standard `[Precision]` works when the Boost preset does not fit. Confirm actual provider column type and nullability.

## Date and time values

For new persisted instants, prefer `DateTime` with UTC semantics and a `Utc` suffix on both the CLR property and database column. For example, use `[CreatedUtc] DateTime CreatedUtc`, `[LastChangedUtc] DateTime LastChangedUtc`, or `[ExpiresUtc] DateTime? ExpiresUtc` for an optional expiration. Generate current instants with `DateTime.UtcNow`, or the UTC clock already used by the application. The suffix and purpose markers communicate intent. The application must assign and normalize the values on every relevant write path.

Accept `DateTimeOffset` at input boundaries when incoming values carry an offset. Use its `UtcDateTime` for the preferred persisted `DateTime`. If the application deliberately persists `DateTimeOffset`, normalize it with `ToUniversalTime()` for portable storage. Store the original offset explicitly when its preservation is a business requirement. Convert UTC instants to the desired timezone for presentation. Establish the meaning of an unspecified `DateTime` before converting it.

Calendar dates and local wall-clock times have different semantics. Prefer `DateOnly` for a calendar-only value such as `BirthDate` when supported by the selected providers. Preserve the domain's local-time or timezone contract when one is needed. Keep established column names, property names and API contracts when extending or refactoring an existing model, including names such as `LastChanged` that already represent UTC. Verify provider storage, precision and materialization before relying on a UTC round trip. [Provider differences](providers.md) · [Change timestamps](delta-replication.md)

## Optional optimistic concurrency

Add a revision column only when a concrete operation needs stale-edit detection or the existing schema requires it. A long-lived edit form is a typical case. Keeping conflict enforcement in application logic allows edits to request a revision check while imports, synchronization and maintenance jobs can update rows without that check. Preserve existing token behavior during a refactor and inspect `IsConcurrencyToken` in the effective model, even when the DDL is unchanged.

- **Selected operations (preferred).** Use `[AutoIncrement]` on one nonnullable `int Revision` property, or `long` if needed. The Boost interceptor advances it on tracked updates. Send the value read when the editor opens back with the save request and compare it to a fresh database value immediately before applying the edit. Handle a stale or missing row through the application's normal conflict flow.
- **Automatic EF checks.** Use `[AutoIncrementConcurrency]` on one nonnullable `int` or `long` when the developer explicitly requires every tracked `SaveChanges` update and delete for the entity to check the original token. EF applies the check as part of the model and throws `DbUpdateConcurrencyException` on a mismatch, including when a background process holds an outdated revision. For detached edits, use the token the client originally read as EF's original value. Set-based, bulk and raw SQL writes need explicit version handling. Initial zero is valid in either Boost mode. [EF concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)

Both Boost modes use `AutoIncrementConcurrencyInterceptor` for tracked updates. Register it when supplying your own context options. The Fluent equivalents `HasAutoIncrement()` and `HasAutoIncrementConcurrency()` set the model annotations used by the interceptor. Verify the revision behavior on tracked updates. [Context and interceptors](context-and-di.md)

### Application-controlled checks for user edits

Add the revision property to the table entity and include it in the edit model returned to the caller. Keep the submitted revision separate from the edited fields on save.

```csharp
[AutoIncrement]
public int Revision { get; set; }
```

For a typical user edit, load the row in a fresh write UoW just before saving. Here `authorizedEntries` is the operation's authorized `QueryTracked()` query from that UoW, and `expectedRevision` is the revision submitted by the editor. The method returns `false` for an unavailable or stale row and `true` for a successful save.

```csharp
var entry = await authorizedEntries.SingleOrDefaultAsync(e => e.Id == id, ct);
if (entry is null || entry.Revision != expectedRevision)
    return false;

entry.Title = title;
entry.LastChangedUtc = DateTime.UtcNow;
await uow.SaveChangesAsync(ct);
return true;
```

A matching revision allows the ordinary tracked save to proceed. The interceptor advances the revision from the tracked original value. Return the newly saved revision or reload the edit model if the user continues editing. A background import can omit the comparison and update normally. For a long-lived or already tracking context, reload the row from the database before comparing and applying the incoming edit, or use a fresh UoW.

### Atomic revision checks for strict protection

A fresh read and comparison detects edits made since the form was opened, up to the time the database row is read. Another writer can still change the row before `SaveChangesAsync` executes. When that window is unacceptable, use a conditional database update that checks and advances the revision in the same statement. Here `authorizedEntries` is an authorized query over the table in the write UoW.

```csharp
var changedAt = DateTime.UtcNow;
var affected = await authorizedEntries
    .Where(entry => entry.Id == id && entry.Revision == expectedRevision)
    .ExecuteUpdateAsync(update => update
        .SetProperty(entry => entry.Title, title)
        .SetProperty(entry => entry.LastChangedUtc, changedAt)
        .SetProperty(entry => entry.Revision, entry => entry.Revision + 1), ct);
```

A result of one row means the edit succeeded. Zero means the row was unavailable or its revision changed. `ExecuteUpdateAsync` runs immediately and bypasses change tracking and save interceptors, so advance the revision explicitly. Check provider translation and reload any tracked copy before using it again. [EF set-based concurrency control](https://learn.microsoft.com/en-us/ef/core/saving/execute-insert-update-delete#concurrency-control-and-rows-affected)

Every write that can invalidate an edit should advance the revision, including unchecked imports and direct SQL updates. The Boost interceptor increments from the tracked original value. Overlapping unchecked tracked writes can therefore save the same next revision or overwrite a more recent revision. When reliable version advancement under simultaneous writes is required, increment the stored value atomically in those updates or serialize the writers. An unconditional set-based import can increment the stored revision without checking the user's expected value.

The billing sample gives every physical table an independent generated `long Id` and an indexed UTC change timestamp. Unique indexes preserve invoice numbers, product codes and `(InvoiceId, LineNo)`. It demonstrates app-assigned public GUIDs, annotated relationships and stable single-column and composite view keys. [Billing entities](../assets/billing/Entities.cs.txt) · [View SQL and rules](routines-and-views.md) · [Schema-equivalence procedure](review-checklist.md)
