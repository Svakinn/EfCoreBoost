# Entity mapping

## Tables and keys

A normal EF Core `DbContext` must discover each mapped type through a `DbSet<T>`, relationship, or explicit registration. Call `modelBuilder.ApplyEfBoostConventions(this, defaultSchema)` after registering the entities and any Boost Fluent intent. Inspect the effective model after local overrides. [Context example](../assets/billing/BillingContext.cs.txt)

- **Author convention.** Set the application schema once on the context. For most new tables, use `[DbAutoUid] public long Id { get; set; }` as the internal primary key. When a public identifier is required, usually keep the numeric key and add a separate `Guid` property initialized with `Guid.NewGuid()`. Add a unique index if the public ID identifies a single row. Apply authorization and tenant or ownership checks for public lookups.
- If the primary key itself must be a GUID, use `public Guid Id { get; set; } = Guid.NewGuid();` with standard `[DatabaseGenerated(DatabaseGeneratedOption.None)]` so EF treats the value as app-assigned. EF discovers `Id` as the key. Use `[DbGuid]` only when a database default is required. For a database-generated GUID primary key, pair it with `[Key]` and verify the provider DDL. [Attribute contracts](attributes.md) · [Provider defaults](providers.md)
- **EF conventions.** EF can discover `Id` or `<Type>Id` as the key and infer on-add generation for single-column numeric and GUID primary keys. Use `[DatabaseGenerated(DatabaseGeneratedOption.None)]` or `ValueGeneratedNever()` for assigned keys. `[DbAutoUid]` configures a single-column key.
- Use standard `[Column("physical_name")]` for an explicit column name. Prefer Boost's `[DbSchema("schema", "physical_table")]` for explicit object names across providers. A mapping renaming an entity class or changing the default schema can change a database object's name.
- Use standard `[Index]` for ordinary indexes and specify uniqueness only when it is a data invariant. Unique and nullable semantics, collations, partial/filtered indexes and check constraints need provider review. Configure unsupported facets in a focused Fluent block, or through the project's existing configuration classes.

### Composite keys

Use the class-level EF Core `[PrimaryKey]` attribute and list its members in key order. Use `HasKey` with the same member order on EF versions without the attribute or when Fluent configuration is needed. Omit property-level `[Key]` on composite key members. Decide whether each member is assigned or generated separately.

Where a new table also needs explicit column layout, use `[Column(Order = 0)]`, `[Column(Order = 1)]` and so on. The `[PrimaryKey]` argument list controls the order in the key constraint. `Column.Order` controls column placement in the table definition. [EF Core primary key attribute](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.primarykeyattribute?view=efcore-10.0) · [EF Core column order](https://learn.microsoft.com/en-us/ef/core/modeling/relational/columns#column-order)

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

[PrimaryKey(nameof(Id), nameof(IdStr))]
[DbSchema("billing", "CustomerTransactions")]
public sealed class CustomerTransaction
{
    [Column(Order = 0)]
    public long Id { get; set; }

    [StrCode, Column(Order = 1)]
    public required string IdStr { get; set; }
}
```

Verify member order in `FindPrimaryKey().Properties` and in the generated primary key constraint. Match composite FK property order to the principal key's order. For views, declare the ordered EF key with `[ViewKey]`. [Keyed views](routines-and-views.md#keyed-view)

## One-to-many relationships

For a simple master-detail relationship, declare the collection on the principal, the FK scalar on the dependent, and standard `[ForeignKey(nameof(ParentId))]` on the dependent navigation. Match the FK scalar's type to the principal key. The nonnullable `long ParentId` makes the relationship required. The nullable `Catalog` navigation can represent an unloaded principal. Use `long?` for an optional relationship to a `long` key. EF usually creates an index on an FK by convention. Use a class-level `[Index]` when you want the index visible in the entity.

```csharp
using System.ComponentModel.DataAnnotations.Schema;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;

public sealed class Catalog
{
    [DbAutoUid]
    public long Id { get; set; }

    [Name]
    public required string Name { get; set; }

    public ICollection<CatalogItem> Items { get; set; } = [];
}

[Index(nameof(ParentId))]
public sealed class CatalogItem
{
    [DbAutoUid]
    public long Id { get; set; }
    public long ParentId { get; set; }

    [StrMed]
    public string? Summary { get; set; }

    [ForeignKey(nameof(ParentId))]
    public Catalog? Catalog { get; set; }
}
```

Use focused Fluent configuration for relationships that need composite FKs, alternate principal keys or other settings that the annotations do not cover. If moving a relationship out of `OnModelCreating`, preserve the principal key, FK column names and order, requiredness, index, constraint name and delete behavior. Remove the equivalent Fluent relationship configuration and inspect the model for shadow FKs or duplicate relationships.

Ordinary relationships default to restriction under Boost. Place `[CascadeDelete]` on the dependent-to-principal navigation only when the relationship requires it. Ownership retains EF's ownership behavior. Newer builds honor `[NoCascadeDelete]` on the same navigation and preserve explicit Fluent behavior. In older releases, a late Fluent override may be required because the global pass can overwrite an earlier setting. Verify both the FK DDL and behavior with tracked dependents. EF may set a nullable FK to null when the principal is removed.

## Value mappings

- Choose a semantic string attribute when the purpose fits, such as `[Name]` for a name or `[SiteUrl]` for a URL. For ordinary medium-length strings, prefer `[StrMed]` (256 in EF metadata) over inventing an exact limit such as 128. Use an exact length when the application or schema requires one. During a schema-preserving refactor, retain an existing 128-character facet even if a size preset would suit a new model. [Attributes](attributes.md)
- Choose deliberate lengths for indexed or externally supplied values. A length facet does not guarantee database enforcement on PostgreSQL `citext`. Some Boost UoW saves also truncate tracked strings at mapped lengths. Validate before saving when excess length should be rejected. For a PostgreSQL database guarantee on `"Number"`, a provider-specific check such as `char_length("Number"::text) <= 50` can enforce the bound. Confirm the SQL uses the actual physical column name. [Data access](data-access.md)
- Use `decimal` with explicit money, quantity, percentage or precision intent. Check scale and rounding in storage, calculations and serialization. A standard `[Precision]` works when the Boost preset does not fit. Confirm actual provider column type and nullability.

## Optional optimistic concurrency

Add concurrency only when the user explicitly requests optimistic concurrency or the existing contract requires it. For new entities leave `[ConcurrencyCheck]`, `[Timestamp]`, `.IsConcurrencyToken()`, `.IsRowVersion()` and `[AutoIncrementConcurrency]` out by default. Preserve existing token behavior during a refactor and inspect `IsConcurrencyToken` in the effective EF model, even if generated DDL is unchanged.

- `[ConcurrencyCheck]` is a standard EF annotation. EF checks the original value of each marked property in tracked update and delete predicates. Apply it only to properties explicitly chosen for conflict detection.
- `[AutoIncrement]` is a Boost marker for a separate `int` or `long` counter that the save interceptor advances on tracked updates. It leaves EF concurrency checking off unless you explicitly configure a token. Use `[DbAutoUid]` for database-generated numeric primary keys.
- If the user requests a Boost version counter with optimistic concurrency, use one dedicated nonnullable `int` or `long` `[AutoIncrementConcurrency]` property per entity and register the Boost save interceptor. Initial zero is valid. Preserve the client's original version as EF's original value on detached updates. Handle `DbUpdateConcurrencyException` according to the app's contract. Set-based, bulk and raw SQL writes need their own version handling. A Fluent-only counter needs a release that lets the interceptor read its metadata. [Context and interceptors](context-and-di.md)

The billing sample shows generated `long` keys, app-assigned public GUIDs, a composite key, Boost length and decimal intent, annotated relationships, and a keyed view. The sample's unique invoice number is an example business invariant. [Billing entities](../assets/billing/Entities.cs.txt) · [View SQL and rules](routines-and-views.md) · [Schema-equivalence procedure](review-checklist.md)
