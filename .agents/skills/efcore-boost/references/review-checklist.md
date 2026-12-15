# Review and schema-preserving refactors

Read the consumer's target framework, resolved versions, nearest entity or migration, factory registrations and provider settings first. Trace at least one real read and write from the entry point through disposal. Record the observations that justify each finding.

## Review existing databases for portability

1. Before extending or updating an existing schema, identify the deployed provider, server version and migration baseline, plus the intended targets. Review the changed tables and their dependencies. When adding a provider, include the schema and SQL objects it must deploy.
2. Inspect the effective EF model, migration snapshots and relevant SQL scripts. Look for native types, identity options and sequences, default and computed SQL, collations and uniqueness rules, concurrency tokens, schema names, cascade paths, and provider-specific views or routines. Check whether a difference changes behavior on an intended target.
3. Report each issue with its location, the affected providers, the behavior at risk and the smallest viable change. For a provider-specific default such as `HasDefaultValueSql("getutcdate()")`, check whether existing writers depend on database generation. Consider `[DbDefaultCurrentUtc]` when preserving that contract, after checking the released API, stored type, UTC semantics and precision. For new application-owned timestamps, assign the value in .NET. Identify whether the proposal preserves the deployed schema or needs a migration, data backfill or API change.
4. Preserve deployed keys, foreign keys and public identifiers unless the requested change calls for changing them. If an existing entity needs a new public ID, propose adding a separate GUID column, populating it for new rows, and backfilling distinct values for existing rows. Enforce requiredness and uniqueness before exposing it. Keep intentional provider-specific behavior in its provider configuration or migrations.
5. Compare generated DDL and prospective migrations against each active provider's snapshot. For a newly targeted engine, inspect a clean baseline. Report which checks used model or SQL inspection and which behaviors were exercised on a real engine. [Database lifecycle](database-lifecycle.md) · [Provider differences](providers.md) · [Verification](testing.md)

## Inspect

- **Mapping:** CLR and relational names, primary and alternate keys, key order, identity and defaults, nullability, converters, string lengths, numeric precision, indexes and uniqueness. Identify shadow FKs or duplicated relationships. Compare delete behavior in the tracked graph and FK DDL. Check `IsConcurrencyToken` for unintended tokens, since a change to concurrency predicates can leave DDL unchanged. Find view mappings that could accidentally create tables or use nonunique keys.
- **Boost use:** Look for missing or misapplied attributes and conventions, conflicting attributes and Fluent configuration, or wrapper/DI dependencies that duplicate standard Boost capabilities. Respect deliberate standard EF mappings and app-specific conventions.
- **Data access:** Check tracking, deferred query lifetime, DbSets versus exposed repos, original version values, cancellation and awaited calls. Identify immediate bulk or raw writes mixed with pending tracked changes. Review read boundary, tenant filters, authorization and explicit OData scope when applicable.
- **Ownership and deployment:** Trace context, connection and transaction creation and disposal, including resets and errors. Check active provider configuration, migrations/snapshots, scripts, collations, extensions, routine/view deployment, and provider-specific SQL. Identify any reliance on APIs absent from the resolved package.

## Classify and report

| Finding | Use when |
| --- | --- |
| Functional defect | Current behavior loses, misreads or fails to persist data, or breaks a required operation. |
| Compatibility risk | A package, provider, schema, existing database or deployment path may behave differently. State the tested target and the unsupported or unknown path. |
| Framework convention violation | A required API precondition or application contract is unmet. Cite the evidence, such as an undiscovered entity or an interceptor missing from a required path. |
| Recommended improvement | The existing implementation works but Boost can simplify it or make the intent clearer. |
| Optional stylistic improvement | A valid mapping or layering choice differs from the author's preferred form without changing behavior. |

For each finding, give a code location, affected operation, evidence, and a minimal correction. Keep review requests read-only unless edits are in scope.

## Verify schema equivalence

1. Capture the old effective model with the same provider, packages and options you intend to use for the refactor. Include resolved object/column names, CLR/store types, facets, keys, relationships, views, indexes, constraints, generated-value strategy and concurrency tokens.
2. Compare old and new relational metadata and generated create SQL. For an existing model, generate a prospective migration against the existing snapshot in an isolated copy if useful. Expect no schema-affecting operations for a mapping-only refactor. Inspect SQL artifacts for procedures and views separately.
3. Investigate any unexpected rename, drop, constraint change, default or identity change before deploying. Where equivalent relational metadata can still change application behavior, test representative reads and writes on the target provider. Document skipped checks.
