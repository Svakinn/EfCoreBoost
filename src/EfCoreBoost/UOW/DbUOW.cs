// Copyright © 2026 Sveinn S. Erlendsson
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using EfCore.Boost.DbRepo;
//using EfCore.Boost.EDM;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.OData.Edm;
using Microsoft.OData.ModelBuilder;
using Microsoft.OData.Edm.Csdl;
using System.Reflection;
using System.Xml;
using System.Data;
using System.Data.Common;
using System.Globalization;
using Npgsql;
using NpgsqlTypes;

namespace EfCore.Boost.UOW
{

    /// <summary>
    /// Unit-of-work over a single DbContext.
    /// Not concurrency-safe: do not use the same UOW instance from multiple concurrent operations, as the underlying EF DbContext is not thread-safe.
    /// Create a new UOW per scope (request/job) and dispose of it when done.
    /// </summary>
    public interface IDbReadUow : IDisposable
    {
        /// <summary>
        /// Returns the underlying EF DbContext instance for advanced scenarios where you need direct access.
        /// By default, this is disabled and will raise an exception if accessed.
        /// Use CanAccessDbContext to check if access is allowed.
        /// </summary>
        /// <returns>The EF´s DBContext</returns>
        DbContext GetDbContext();

        /// <summary>
        /// For some scenarios access to the dbconnection may be helpful
        /// This method returns the current DbConnection instance (from the dbcontext)
        /// </summary>
        /// <returns></returns>
        DbConnection GetDbConnection();

        /// <summary>
        /// For some scenarios access to the dbconnection may be helpful, but we need to be able to make sure it is open
        /// </summary>
        /// <returns></returns>
        Task<DbConnection> EnsureDbConnectionOpenAsync();

        DbConnection EnsureDbConnectionOpenSynchronized();

        /// <summary>
        /// For checking if the underlying DbContext is available or not via GetDbContext()
        /// </summary>
        bool CanAccessDbContext { get; }

        /// <summary>
        /// Returns the EDMX metadata XML representation of the model. Used by OData endpoints.
        /// </summary>
        /// <param name="configure">Optional delegate to configure the OData model builder (add functions, actions, etc.)</param>
        /// <returns></returns>
        string Metadata(Action<ODataConventionModelBuilder>? configure = null);

        /// <summary>
        /// Override default command timeout (in seconds)
        /// </summary>
        /// <param name="seconds">New command time limit in seconds</param>
        void SetCommandTimeout(int seconds);

        /// <summary>
        /// Gets the Entity Data Model (EDM) associated with the dataset. Also used by OData endpoints.
        /// </summary>
        /// <param name="configure">Optional delegate to configure the OData model builder (add functions, actions, etc.)</param>
        /// <returns>An <see cref="IEdmModel"/> instance representing the EDM for the current context.</returns>
        IEdmModel GetModel(Action<ODataConventionModelBuilder>? configure = null);

        /// <summary>
        /// Gets the type of database associated with the current context.
        /// This is currently any of MySql, PostgreSql, SqlServer
        /// </summary>
        DatabaseType DbType { get; }

#pragma warning disable CS1570 // XML comment has badly formed XML
        /// <summary>
        /// Builds an IQueryable<T> from a provider-correct routine (function or query-shaped procedure).
        /// The routine must return rows matching entity T, otherwise materialization will fail.
        /// The query is not executed here; it runs when enumerated and may be further composed.
        /// Composability (Where/OrderBy) depends on the provider and SQL form. PostgresSQL and SQL Server are
        /// generally more capable than MySQL in this area
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="schema">Database schema</param>
        /// <param name="routineName">Routine name (sp or func)</param>
        /// <param name="parameters">Optional list of parameters to pass to the routine</param>
        /// <returns></returns>
        IQueryable<T> SetUpRoutineQuery<T>(string schema, string routineName, List<DbParmInfo>? parameters = null) where T : class;
#pragma warning restore CS1570 // XML comment has badly formed XML
        /// <summary>
        /// Calls a non-query routine (stored procedure) with the given parameters.
        /// </summary>
        /// <param name="schema">Database schema</param>
        /// <param name="routineName">Routine name (sp or func)</param>
        /// <param name="parameters">Optional list of parameters to pass to the routine</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns></returns>
        Task<int> RunRoutineNonQueryAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineNonQueryAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        int RunRoutineNonQuerySynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a SQL script that may contain multiple statements.
        /// Splits the input into executable batches based on the active database provider.
        /// </summary>
        /// <param name="scriptContent">A single statement or a multi-statement script.</param>
        /// <param name="useTransaction">
        /// If true, executes all batches inside a single transaction.
        /// Use only for data-only scripts. Many DDL statements are non-transactional or forbidden in a transaction (provider-dependent).
        /// </param>
        /// <param name="ct">Cancellation token.</param>
        Task ExecSqlScriptAsync(string scriptContent, bool useTransaction = false, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of ExecSqlScriptAsync
        /// </summary>
        /// <param name="scriptContent"></param>
        /// <param name="useTransaction"></param>
        void ExecSqlScriptSynchronized(string scriptContent, bool useTransaction = false);

        /// <summary>
        /// Executes a single SQL statement as a non-query (CommandType.Text).
        /// This is intended for one statement only (INSERT, UPDATE, DELETE, DDL, etc.).
        /// Do not use it for multi-statement scripts; use ExecSqlScriptAsync for such instead.
        /// </summary>
        Task<int> ExecuteNonQueryAsync(string sql, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of ExecuteNonQueryAsync
        /// </summary>
        int ExecuteNonQuerySynchronized(string sql, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a SQL script (multiple statements) as non-queries.
        /// The script is executed while connected to an admin database, instead of the current database.
        /// Usually this is only used for migration tasks like creating or dropping a database.
        /// </summary>
        /// <param name="scriptContent">The SQL script to execute.</param>
        /// <param name="parameters">Optional parameters (not recommended for scripts).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Total number of rows affected by all statements.</returns>
        Task<int> ExecuteAdminDbSqlScriptAsync(string scriptContent, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of ExecuteAdminDbSqlScriptAsync
        /// </summary>
        int ExecuteAdminDbSqlScriptSynchronized(string scriptContent, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Runs <paramref name="work"/> inside a resilient EF Core transaction (ExecutionStrategy-aware).
        /// Use this when the operations must be atomic (commit/rollback handled by the UOW).
        /// The transaction is created on the current DbContext connection, so any commands executed on the same
        /// connection (including bulk operations that accept a DbTransaction) can participate.
        /// Notes:
        /// - If the provider enables transient retries (e.g., Azure SQL), the work delegate may be retried.
        /// - Keep <paramref name="work"/> deterministic and avoid non-idempotent external side effects.
        /// </summary>
        /// <param name="work">Async delegate to execute within the transaction.</param>
        /// <param name="iso">Isolation level for the transaction.</param>
        /// <param name="ct">Cancellation token.</param>
        Task RunInTransactionAsync(Func<CancellationToken, Task> work, IsolationLevel iso = IsolationLevel.ReadCommitted, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunInTransactionAsync
        /// </summary>
        /// <param name="work"></param>
        /// <param name="iso"></param>
        void RunInTransactionSynchronized(Action work, IsolationLevel iso = IsolationLevel.ReadCommitted);

        /// <summary>
        /// Executes a scalar database routine and returns the result as a nullable 64-bit integer.
        /// </summary>
        /// <param name="schema">The name of the database schema that contains the routine to execute.</param>
        /// <param name="routineName">The name of the routine to execute. (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>The scalar value from the routine</returns>
        Task<long?> RunRoutineLongAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineLongAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        long? RunRoutineLongSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine and returns the result as a nullable 32-bit integer.
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName">Routine name (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns></returns>
        Task<int?> RunRoutineIntAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineIntAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        int? RunRoutineIntSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Synchronized version of RunRoutineStringAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        string? RunRoutineStringSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine and returns the result as a nullable string
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName">Routine name (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns></returns>
        Task<string?> RunRoutineStringAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);


        /// <summary>
        /// Executes a scalar database routine and returns the result as a nullable decimal.
        /// </summary>
        /// <param name="schema">The name of the database schema that contains the routine to execute.</param>
        /// <param name="routineName">The name of the routine to execute. (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>The scalar value from the routine</returns>
        Task<decimal?> RunRoutineDecimalAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineDecimalAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        decimal? RunRoutineDecimalSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine and returns the result as a nullable DateTime.
        /// </summary>
        /// <param name="schema">The name of the database schema that contains the routine to execute.</param>
        /// <param name="routineName">The name of the routine to execute. (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>The scalar value from the routine</returns>
        Task<DateTime?> RunRoutineDateTimeAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineDateTimeAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        DateTime? RunRoutineDateTimeSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine and returns the result as a nullable DateTimeOffset.
        /// </summary>
        /// <param name="schema">The name of the database schema that contains the routine to execute.</param>
        /// <param name="routineName">The name of the routine to execute. (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>The scalar value from the routine</returns>
        Task<DateTimeOffset?> RunRoutineDateTimeOffsetAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineDateTimeOffsetAsync
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        DateTimeOffset? RunRoutineDateTimeOffsetSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine pre-made for returning a list of 64-bit integers.
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName">Routine name (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns></returns>
        Task<List<long>> RunRoutineLongListAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineLongListAsync
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        List<long> RunRoutineLongListSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine pre-made for returning a list of 32-bit integers.
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName">Routine name (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns></returns>
        Task<List<int>> RunRoutineIntListAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineIntListAsync
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        List<int> RunRoutineIntListSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);

        /// <summary>
        /// Executes a scalar database routine pre-made for returning a list of strings.
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName">Routine name (Case sensitive)</param>
        /// <param name="parameters">An optional list of parameters to pass to the routine.</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns></returns>
        Task<List<string>> RunRoutineStringListAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of RunRoutineStringListAsync
        /// </summary>
        /// <param name="schema">Schema name</param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        List<string> RunRoutineStringListSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null);


        /// <summary>
        /// Execute a stored procedure that returns a list of Entities of a particular type T
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        List<T> RunRoutineQuerySynchronized<T>(string schema, string routineName, List<DbParmInfo>? parameters = null) where T : class;

        /// <summary>
        /// Execute a stored procedure that returns a list of Entities of a particular type T
        /// </summary>
        /// <param name="schema"></param>
        /// <param name="routineName"></param>
        /// <param name="parameters"></param>
        /// <param name="ct"></param>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        Task<List<T>> RunRoutineQueryAsync<T>(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)  where T : class;
    }

    public interface IDbUow : IDbReadUow {

        /// <summary>
        /// Saves pending changes to the database. Applies internal normalization/truncation rules before saving.
        /// </summary>
        /// <param name="ct">A cancellation token that can be used to cancel the asynchronous operation.</param>
        /// <returns></returns>
        Task SaveChangesAsync(CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of SaveChangesAsync
        /// </summary>
        void SaveChangesSynchronized();

        /// <summary>
        /// Saves all pending changes to the data store and creates a new entity instance for further
        /// editing. This is useful when performing large inserts/updates in batches to reduce change-tracker overhead.
        /// </summary>
        /// <param name="ct">A cancellation token that can be used to cancel the asynchronous operation.</param>
        /// <returns></returns>
        Task SaveChangesAndNewAsync(CancellationToken ct = default);

        /// <summary>
        /// Synchronized version of SaveChangesAndNewAsync
        /// </summary>
        void SaveChangesAndNewSynchronized();

        /// <summary>
        /// Determines whether the current Unit of Work contains any Added, Modified,
        /// or Deleted entities. Runs change detection before inspecting the tracker.
        /// </summary>
        bool HasChanges();

        /// <summary>
        /// Returns counts of all pending Added, Modified, and Deleted entities across
        /// the current Unit of Work. Runs change detection before creating the snapshot.
        /// </summary>
        UowChangeSummary ChangeSummary();

        /// <summary>
        /// Returns a snapshot of all pending entity changes across the current Unit of Work,
        /// including an entity type, state, and affected scalar properties.
        /// </summary>
        IReadOnlyList<UowEntityChange> Changes();

        /// <summary>
        /// Returns all entities currently tracked by the Unit of Work, including Unchanged
        /// and Deleted entities. Does not query the database or run change detection.
        /// </summary>
        IReadOnlyList<object> TrackedEntities();

        /// <summary>
        /// Rejects pending scalar changes across the entire Unit of Work. Modified values
        /// are restored, Added entities are detached, and Deleted entities become Unchanged.
        /// </summary>
        /// <returns>The number of entity changes rejected.</returns>
        int RejectAllChanges();

        /// <summary>
        /// Stops tracking every entity in the Unit of Work. CLR objects retain their current
        /// values, but the DbContext will no longer persist changes made to them.
        /// </summary>
        void ClearTracking();

        /// <summary>
        /// Gets or sets whether EF Core automatically detects tracked property changes.
        /// Prefer <see cref="WithAutoDetectChangesDisabled()"/> when disabling it temporarily.
        /// </summary>
        bool AutoDetectChangesEnabled { get; set; }

        /// <summary>
        /// Enables or disables automatic change detection in the underlying DbContext.
        /// Set to <c>false</c> when performing bulk inserts (e.g., via <c>AddRange</c>) to improve performance.
        /// Remember to restore the original setting after doing your things.
        /// </summary>
        /// <param name="enable">True to enable automatic change detection; false to disable.</param>
        void SetAutoDetectChanges(bool enable);

        /// <summary>
        /// Returns the current state of automatic change detection in the DbContext.
        /// </summary>
        bool IsAutoDetectChangesEnabled();

        /// <summary>
        /// Triggers manual change detection. Useful when <c>AutoDetectChanges</c> is disabled,
        /// and you need EF to process changes before calling <c>SaveChanges</c>.
        /// </summary>
        void DetectChanges();

        /// <summary>
        /// Temporarily disables automatic change detection for the current DbContext.
        /// Automatically restores the original state when the returned IDisposable is disposed.
        /// Use with a <c>using</c> block to safely wrap bulk insert operations.
        /// </summary>
        /// <returns>An IDisposable that restores the original AutoDetectChanges setting on disposal.</returns>
        IDisposable WithAutoDetectChangesDisabled();
    }

    /// <summary>
    /// Snapshot containing counts of all pending changes in a Unit of Work.
    /// </summary>
    public sealed record UowChangeSummary(int Added, int Modified, int Deleted)
    {
        /// <summary>Total number of Added, Modified, and Deleted entities.</summary>
        public int Count => Added + Modified + Deleted;

        /// <summary>True when the snapshot contains at least one pending change.</summary>
        public bool HasChanges => Count > 0;
    }

    /// <summary>
    /// Describes one pending Unit-of-Work entity change and its affected scalar properties.
    /// </summary>
    public sealed record UowEntityChange(
        object Entity,
        Type EntityType,
        EntityState State,
        IReadOnlyList<PropertyChange> Properties);

        public abstract class DbUow<TCtx> : DbReadUow<TCtx> where TCtx : DbContext
    {
        protected DbUow(Func<TCtx> ctxFactory) : base(ctxFactory)
        {
        }

        protected DbUow(IUowFactory<TCtx> factory) : base(factory)
        {
        }

        #region save changes
        // See interface for documentation
        public virtual async Task SaveChangesAsync(CancellationToken ct = default)
        {
            NormalizeDateTimeValues();
            TruncateStringValues();
            await Ctx.SaveChangesAsync(ct);
        }

        // See interface for documentation
        public virtual void SaveChangesSynchronized()
        {
            NormalizeDateTimeValues();
            TruncateStringValues();
            Ctx.SaveChanges();
        }

        // See interface for documentation
        // Remarks:
        // Not valid while a transaction is active on this UOW instance.
        public async Task SaveChangesAndNewAsync(CancellationToken ct = default)
        {
            EnsureNoResetTransaction();
            try
            {
                this.NormalizeDateTimeValues();
                this.TruncateStringValues();
                await this.Ctx.SaveChangesAsync(ct);
            }
            catch (Exception saveError)
            {
                RecreateAfterSaveFailure(saveError);
                throw;
            }
            RecreateContext();
        }

        // See interface for documentation
        public void SaveChangesAndNewSynchronized()
        {
            EnsureNoResetTransaction();
            try
            {
                this.NormalizeDateTimeValues();
                this.TruncateStringValues();
                this.Ctx.SaveChanges();
            }
            catch (Exception saveError)
            {
                RecreateAfterSaveFailure(saveError);
                throw;
            }
            RecreateContext();
        }

        private void EnsureNoResetTransaction()
        {
            if (CurrentTx != null || Ctx.Database.CurrentTransaction != null)
                throw new InvalidOperationException("The context cannot be replaced while a transaction is active.");
        }

        private void RecreateAfterSaveFailure(Exception saveError)
        {
            try
            {
                RecreateContext();
            }
            catch (Exception resetError)
            {
                throw new AggregateException("Saving changes and replacing the context both failed.", saveError, resetError);
            }
        }
        #endregion

        #region ChangeTracker tuning

        // See interface for documentation
        public bool HasChanges()
        {
            Ctx.ChangeTracker.DetectChanges();
            return Ctx.ChangeTracker.HasChanges();
        }

        // See interface for documentation
        public UowChangeSummary ChangeSummary()
        {
            Ctx.ChangeTracker.DetectChanges();
            var entries = Ctx.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
            return new UowChangeSummary(
                entries.Count(entry => entry.State == EntityState.Added),
                entries.Count(entry => entry.State == EntityState.Modified),
                entries.Count(entry => entry.State == EntityState.Deleted));
        }

        // See interface for documentation
        public IReadOnlyList<UowEntityChange> Changes()
        {
            Ctx.ChangeTracker.DetectChanges();
            return Ctx.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => new UowEntityChange(
                    entry.Entity,
                    entry.Metadata.ClrType,
                    entry.State,
                    entry.Properties
                        .Where(property => entry.State != EntityState.Modified || property.IsModified)
                        .Select(property => new PropertyChange(
                            property.Metadata.Name,
                            property.OriginalValue,
                            property.CurrentValue))
                        .ToList()))
                .ToList();
        }

        // See interface for documentation
        public IReadOnlyList<object> TrackedEntities() => Ctx.ChangeTracker.Entries()
            .Where(entry => entry.State != EntityState.Detached)
            .Select(entry => entry.Entity).ToList();

        // See interface for documentation
        public int RejectAllChanges()
        {
            Ctx.ChangeTracker.DetectChanges();
            // Detaching Added entries mutates the tracker, so materialize before changing states.
            var entries = Ctx.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
            foreach (var entry in entries)
            {
                switch (entry.State)
                {
                    case EntityState.Modified:
                        entry.CurrentValues.SetValues(entry.OriginalValues);
                        entry.State = EntityState.Unchanged;
                        break;
                    case EntityState.Added:
                        entry.State = EntityState.Detached;
                        break;
                    case EntityState.Deleted:
                        entry.CurrentValues.SetValues(entry.OriginalValues);
                        entry.State = EntityState.Unchanged;
                        break;
                }
            }
            return entries.Count;
        }

        // See interface for documentation
        public void ClearTracking() => Ctx.ChangeTracker.Clear();

        // See interface for documentation
        public bool AutoDetectChangesEnabled
        {
            get => Ctx.ChangeTracker.AutoDetectChangesEnabled;
            set => Ctx.ChangeTracker.AutoDetectChangesEnabled = value;
        }

        // See interface for documentation
        public void SetAutoDetectChanges(bool enable) => Ctx.ChangeTracker.AutoDetectChangesEnabled = enable;

        // See interface for documentation
        public bool IsAutoDetectChangesEnabled() => Ctx.ChangeTracker.AutoDetectChangesEnabled;

        // See interface for documentation
        public void DetectChanges() => Ctx.ChangeTracker.DetectChanges();

        /// <summary>
        /// Internal disposable helper for restoring a setting when disposed.
        /// Used by <c>WithAutoDetectChangesDisabled()</c> to reset AutoDetectChanges state.
        /// </summary>
        private class DelegateDisposable : IDisposable
        {
            private readonly Action _onDispose;

            /// <summary>
            /// Initializes a new instance of the <see cref="DelegateDisposable"/> class with a callback to execute on disposal.
            /// </summary>
            /// <param name="onDispose">The action to execute when disposed of.</param>
            public DelegateDisposable(Action onDispose) => _onDispose = onDispose;

            /// <summary>
            /// Invokes the stored disposal action.
            /// </summary>
            public void Dispose() => _onDispose();
        }

        // See interface for documentation
        public IDisposable WithAutoDetectChangesDisabled()
        {
            var original = Ctx.ChangeTracker.AutoDetectChangesEnabled;
            Ctx.ChangeTracker.AutoDetectChangesEnabled = false;
            return new DelegateDisposable(() => Ctx.ChangeTracker.AutoDetectChangesEnabled = original);
        }
        #endregion
    }

    /// <summary>
    /// Base unit of a work class to be extended by inherited classes, doing the actual db work.
    /// Not concurrency-safe: do not use the same UOW instance from multiple concurrent operations, as the underlying EF DbContext is not thread-safe.
    /// </summary>
    public abstract class DbReadUow<TCtx> : IDbReadUow where TCtx : DbContext
    {
        private readonly Func<TCtx> _ctxFactory;
        private readonly IConnectionAwareUowFactory<TCtx>? _connectionFactory;
        private DbConnection? _retainedConnection;
        protected TCtx Ctx;
        public DatabaseType DbType { get; private set; }
        private bool _disposed;
        //EDM model caching
        private IEdmModel? _cachedEdmModel;
        private readonly object _edmLock = new();
        //Transaction support
        protected IDbContextTransaction? CurrentTx;
        private readonly SemaphoreSlim _sync = new(1, 1);
        //Override this to true if you want the underlying DbContext to be available via GetDbContext
        protected virtual bool AllowDbContextAccess => false;

        /// <summary>
        /// Store configuration for use by helper methods, such as admin connection string building.
        /// </summary>
        protected IConfiguration? Configuration { get; set; }

        /// <summary>
        /// Store the configuration name for use by helper methods, such as admin connection string building.
        /// </summary>
        protected string? ConfigName { get; set; }

        protected DbReadUow(Func<TCtx> ctxFactory)
        {
            ArgumentNullException.ThrowIfNull(ctxFactory);
            _ctxFactory = ctxFactory;
            (Ctx, DbType) = CreateContext();
        }

        protected DbReadUow(IUowFactory<TCtx> factory)
        {
            ArgumentNullException.ThrowIfNull(factory);

            this._ctxFactory = factory.Create;
            this._connectionFactory = factory as IConnectionAwareUowFactory<TCtx>;

            _retainedConnection = _connectionFactory?.CreateConnection();
            try
            {
                (Ctx, DbType) = CreateContext();
            }
            catch
            {
                _retainedConnection?.Dispose();
                throw;
            }
        }

        /// See interface for documentation
        public DbContext GetDbContext()
        {
            if (!AllowDbContextAccess)
                throw new InvalidOperationException(
                    "Direct DbContext access is disabled for this Unit of Work. " +
                    "Override AllowDbContextAccess to true if this UOW intentionally exposes the underlying DbContext.");

            return Ctx;
        }

        public bool CanAccessDbContext => AllowDbContextAccess;

        public DbConnection GetDbConnection() => Ctx.Database.GetDbConnection();

        public async Task<DbConnection> EnsureDbConnectionOpenAsync()
        {
            var conn = Ctx.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await Ctx.Database.OpenConnectionAsync();
            return conn;
        }

        public DbConnection EnsureDbConnectionOpenSynchronized()
        {
            var conn = Ctx.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                 Ctx.Database.OpenConnection();
            return conn;
        }

        protected void RecreateContext()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var (replacement, dbType) = CreateContext();
            if (ReferenceEquals(replacement, Ctx))
                throw new InvalidOperationException("The context factory must return a new context when resetting a unit of work.");

            var previous = Ctx;
            Ctx = replacement;
            DbType = dbType;
            previous.Dispose();
        }

        private (TCtx Context, DatabaseType Type) CreateContext()
        {
            var context = _retainedConnection is { } connection ? _connectionFactory!.Create(connection) : _ctxFactory();
            try
            {
                return (context, DetectDbType(context));
            }
            catch
            {
                context.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Detect db type by provider
        /// </summary>
        /// <returns></returns>
        static DatabaseType DetectDbType(DbContext ctx)
        {
            var p = ctx.Database.ProviderName?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(p)) return DatabaseType.Unknown;
            if (p.Contains("sqlserver")) return DatabaseType.SqlServer;
            if (p.Contains("postgres")) return DatabaseType.PostgreSql;
            if (p.Contains("mysql")) return DatabaseType.MySql;
            if (p.Contains("sqlite")) return DatabaseType.Sqlite;
            if (p.Contains("oracle")) return DatabaseType.Oracle;
            if (p.Contains("inmemory")) return DatabaseType.InMemory;
            return DatabaseType.Unknown;
        }

        /// See interface for documentation
        public void SetCommandTimeout(int seconds)
        {
            this.Ctx.Database.SetCommandTimeout(seconds);
        }

        // See interface for documentation
        public string Metadata(Action<ODataConventionModelBuilder>? configure = null)
        {
            return SerializeEdmModelXml(GetModel(configure));
        }

        /// See interface for documentation
        public IEdmModel GetModel(Action<ODataConventionModelBuilder>? configure = null)
        {
            if (configure == null && this._cachedEdmModel != null) return this._cachedEdmModel;
            if (configure == null)
            {
                lock (this._edmLock)
                {
                    this._cachedEdmModel ??= BuildEdmModelFromUow();
                }
                return this._cachedEdmModel;
            }
            return BuildEdmModelFromUow(configure);
        }

        #region EDM Building

        private IEdmModel BuildEdmModelFromUow(Action<ODataConventionModelBuilder>? configure = null)
        {
            var uowType = this.GetType();
            var repoProps = uowType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.PropertyType.IsGenericType &&
                            (p.PropertyType.GetGenericTypeDefinition() == typeof(EfRepo<>) ||
                             p.PropertyType.GetGenericTypeDefinition() == typeof(EfReadRepo<>) ||
                             p.PropertyType.GetGenericTypeDefinition() == typeof(EfLongIdRepo<>) ||
                             p.PropertyType.GetGenericTypeDefinition() == typeof(EfLongIdReadRepo<>)));

            var types = repoProps.Select(p => new KeyValuePair<string, Type>(p.Name, p.PropertyType.GetGenericArguments()[0]));
            return BuildEdmModelInternal(types, configure);
        }

        private IEdmModel BuildEdmModelInternal(IEnumerable<KeyValuePair<string, Type>> entityTypes, Action<ODataConventionModelBuilder>? configure = null)
        {
            var builder = new ODataConventionModelBuilder();
            var added = new List<(Type ClrType, EntityTypeConfiguration EdmType)>();
            foreach (var kvp in entityTypes)
            {
                var efType = Ctx.Model.FindEntityType(kvp.Value);
                if (efType?.IsOwned() == true) continue;
                if (efType?.FindPrimaryKey() == null) continue;
                var edmType = builder.AddEntityType(kvp.Value);
                builder.AddEntitySet(kvp.Key, edmType);
                added.Add((kvp.Value, edmType));
            }
            foreach (var x in added)
                EdmApplyEfPrimaryKey(x.EdmType, x.ClrType);
            configure?.Invoke(builder); // Allow custom configuration (functions, actions, etc.)
            return builder.GetEdmModel();
        }

        private void EdmApplyEfPrimaryKey(EntityTypeConfiguration edmType, Type clrType)
        {
            var et = Ctx.Model.FindEntityType(clrType);
            var pk = et?.FindPrimaryKey();
            if (pk == null || pk.Properties.Count == 0) return;
            foreach (var k in pk.Properties)
            {
                var pi = clrType.GetProperty(k.Name, BindingFlags.Public | BindingFlags.Instance);
                if (pi == null)
                    throw new InvalidOperationException($"Primary key property '{k.Name}' not found on CLR type '{clrType.Name}'.");
                edmType.HasKey(pi);
            }
        }

        private string SerializeEdmModelXml(IEdmModel model)
        {
            using var sw = new StringWriter();
            using var xw = XmlWriter.Create(sw, new XmlWriterSettings { Indent = true });
            if (CsdlWriter.TryWriteCsdl(model, xw, CsdlTarget.OData, out var errors))
            {
                xw.Flush();
                return sw.ToString(); // EDMX XML
            }
            return string.Join("\n", errors.Select(e => e.ErrorMessage));
        }

        #endregion

        /// <summary>
        /// Used for generating an exception message including all inner exceptions
        /// </summary>
        /// <param name="ex"></param>
        /// <returns>Encapsulated full error text</returns>
        public static string SqlExceptionMessages(SqlException ex)
        {
            var ret = "";
            if (ex.Errors is { Count: > 0 })
            {
                foreach (var err in ex.Errors)
                    ret += "\r\n" + err;
                ret += "\r\n";
            }
            return ret;
        }

        #region command/script execution

        #region supply admin connection string
        protected virtual string GetProviderNameFromDbType()
        {
            return DbType switch
            {
                DatabaseType.SqlServer => "sqlserver",
                DatabaseType.PostgreSql => "postgresql",
                DatabaseType.MySql => "mysql",
                _ => throw new NotSupportedException($"Unsupported DbType '{DbType}'.")
            };
        }

        protected virtual string? GetAdminConnectionString()
        {
            if (Configuration != null)
                return SecureContextFactory.BuildAdminConnectionString(Configuration, ConfigName ?? string.Empty);
            return null;
        }

        protected virtual string? GetAdminProvider()
        {
            if (Configuration != null)
            {
                var name = ConfigName ?? Configuration["DefaultAppConnName"];
                if (!string.IsNullOrWhiteSpace(name))
                    return CFG.DbConnectionCfg.Get(Configuration, name)?.Provider;
            }
            return null;
        }

        protected virtual DbConnection CreateAdminConnection()
        {
            var connStr = GetAdminConnectionString();
            if (string.IsNullOrWhiteSpace(connStr))
                throw new InvalidOperationException("Admin connection string not configured for this UOW.");
            var provider = GetAdminProvider();
            var prov = SecureContextFactory.NormalizeProvider(provider ?? DbType.ToString());
            return prov switch
            {
                "sqlserver" => new SqlConnection(connStr),
                "postgresql" => new NpgsqlConnection(connStr),
                "mysql" => new MySqlConnector.MySqlConnection(connStr),
                _ => throw new NotSupportedException($"Admin connection not supported for provider '{prov}'.")
            };
        }
        #endregion

        #region command execution

        // See interface for documentation
        public async Task<int> RunRoutineNonQueryAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.NonQuery, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            return await oc.Cmd.ExecuteNonQueryAsync(ct);
        }

        // See interface for documentation
        public async Task<int> ExecuteNonQueryAsync(string sql, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = sql;
            oc.Cmd.CommandType = CommandType.Text;
            ToDbParms(parameters, oc.Cmd);
            return await oc.Cmd.ExecuteNonQueryAsync(ct);
        }

        // See interface for documentation
        public int RunRoutineNonQuerySynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.NonQuery, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            return oc.Cmd.ExecuteNonQuery();
        }

        // See interface for documentation
        public int ExecuteNonQuerySynchronized(string sql, List<DbParmInfo>? parameters = null)
        {
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = sql;
            oc.Cmd.CommandType = CommandType.Text;
            ToDbParms(parameters, oc.Cmd);
            return oc.Cmd.ExecuteNonQuery();
        }

        // See interface for documentation
        public async Task<int> ExecuteAdminDbSqlScriptAsync(string scriptContent, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(scriptContent))
                return 0;
            if (this.CurrentTx != null)
                throw new InvalidOperationException("ExecuteAdminDbSqlScriptAsync cannot be used while a transaction is active.");
            var scripts = ScriptSplitter(scriptContent).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (scripts.Count == 0) return 0;
            await using var conn = CreateAdminConnection();
            await conn.OpenAsync(ct);
            int totalAffected = 0;
            foreach (var sql in scripts)
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.CommandType = CommandType.Text;
                ToDbParms(parameters, cmd);
                totalAffected += await cmd.ExecuteNonQueryAsync(ct);
            }
            return totalAffected;
        }

        // See interface for documentation
        public int ExecuteAdminDbSqlScriptSynchronized(string scriptContent, List<DbParmInfo>? parameters = null)
        {
            if (string.IsNullOrWhiteSpace(scriptContent))
                return 0;
            if (this.CurrentTx != null)
                throw new InvalidOperationException("ExecuteAdminDbSqlScriptSynchronized cannot be used while a transaction is active.");
            var scripts = ScriptSplitter(scriptContent).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (scripts.Count == 0) return 0;
            using var conn = CreateAdminConnection();
            conn.Open();
            int totalAffected = 0;
            foreach (var sql in scripts)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.CommandType = CommandType.Text;
                ToDbParms(parameters, cmd);
                totalAffected += cmd.ExecuteNonQuery();
            }
            return totalAffected;
        }

        #endregion

        #region Routine execution

        // See interface for documentation
        public async Task<long?> RunRoutineLongAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = await oc.Cmd.ExecuteScalarAsync(ct);
            return result != null && result != DBNull.Value ? Convert.ToInt64(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public long? RunRoutineLongSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = oc.Cmd.ExecuteScalar();
            return result != null && result != DBNull.Value ? Convert.ToInt64(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public async Task<int?> RunRoutineIntAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = await oc.Cmd.ExecuteScalarAsync(ct);
            return result != null && result != DBNull.Value ? Convert.ToInt32(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public int? RunRoutineIntSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = oc.Cmd.ExecuteScalar();
            return result != null && result != DBNull.Value ? Convert.ToInt32(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public async Task<string?> RunRoutineStringAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = await oc.Cmd.ExecuteScalarAsync(ct);
            return result != null && result != DBNull.Value ? Convert.ToString(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public string? RunRoutineStringSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = oc.Cmd.ExecuteScalar();
            return result != null && result != DBNull.Value ? Convert.ToString(result, CultureInfo.InvariantCulture) : null;
        }


        // See interface for documentation
        public async Task<decimal?> RunRoutineDecimalAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = await oc.Cmd.ExecuteScalarAsync(ct);
            return result != null && result != DBNull.Value ? Convert.ToDecimal(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public decimal? RunRoutineDecimalSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = oc.Cmd.ExecuteScalar();
            return result != null && result != DBNull.Value ? Convert.ToDecimal(result, CultureInfo.InvariantCulture) : null;
        }

        // See interface for documentation
        public async Task<DateTime?> RunRoutineDateTimeAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = await oc.Cmd.ExecuteScalarAsync(ct);
            return ToDateTimeOrNull(result);
        }

        // See interface for documentation
        public DateTime? RunRoutineDateTimeSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            return ToDateTimeOrNull(oc.Cmd.ExecuteScalar());
        }

        // See interface for documentation
        public async Task<DateTimeOffset?> RunRoutineDateTimeOffsetAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var result = await oc.Cmd.ExecuteScalarAsync(ct);
            return ToDateTimeOffsetOrNull(result);
         }

        // See interface for documentation
        public DateTimeOffset? RunRoutineDateTimeOffsetSynchronized(string schema, string routineName,
            List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Scalar, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            return ToDateTimeOffsetOrNull(oc.Cmd.ExecuteScalar());
        }

        internal static DateTimeOffset? ToDateTimeOffsetOrNull(object? result)
        {
            return result switch
            {
                null or DBNull => null,
                DateTimeOffset dto => dto,
                DateTime dt => dt.Kind switch
                {
                    DateTimeKind.Utc => new DateTimeOffset(dt),
                    DateTimeKind.Local => new DateTimeOffset(dt.ToUniversalTime()),
                    _ => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc))
                },
                _ => DateTimeOffset.Parse(Convert.ToString(result, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture)
            };
        }

        internal static DateTime? ToDateTimeOrNull(object? result)
        {
            return result switch
            {
                null or DBNull => null,
                DateTime dt => dt.Kind switch
                {
                    DateTimeKind.Utc => dt,
                    DateTimeKind.Local => dt.ToUniversalTime(),
                    _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
                },
                DateTimeOffset dto => dto.UtcDateTime,
                _ => DateTime.Parse(
                    Convert.ToString(result, CultureInfo.InvariantCulture)!,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)
            };
        }

        // See interface for documentation
        public async Task<List<long>> RunRoutineLongListAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var list = new List<long>();
            await using var reader = await oc.Cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetInt64(0));
            }
            return list;
        }

        // See interface for documentation
        public List<long> RunRoutineLongListSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var list = new List<long>();
            using var reader = oc.Cmd.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetInt64(0));
            }
            return list;
        }

        // See interface for documentation
        public async Task<List<int>> RunRoutineIntListAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var list = new List<int>();
            await using var reader = await oc.Cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetInt32(0));
            }
            return list;
        }

        // See interface for documentation
        public List<int> RunRoutineIntListSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var list = new List<int>();
            using var reader = oc.Cmd.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetInt32(0));
            }
            return list;
        }

        // See interface for documentation
        public async Task<List<string>> RunRoutineStringListAsync(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters);
            await using var oc = await CmdHelper.OpenCmdAsync(Ctx, ct);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var list = new List<string>();
            await using var reader = await oc.Cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetString(0));
            }
            return list;
        }

        // See interface for documentation
        public List<string> RunRoutineStringListSynchronized(string schema, string routineName, List<DbParmInfo>? parameters = null)
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters);
            using var oc = CmdHelper.OpenCmdSynchronized(Ctx);
            oc.Cmd.CommandText = call.Text;
            oc.Cmd.CommandType = CalcCommandType(call.Mode);
            ToDbParms(parameters, oc.Cmd);
            var list = new List<string>();
            using var reader = oc.Cmd.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0))
                    list.Add(reader.GetString(0));
            }
            return list;
        }

        #endregion

        #endregion

        #region Transactions
        // See interface for documentation
        private async Task RunInTransactionAsync(Func<DbTransaction, CancellationToken, Task> work, IsolationLevel iso = IsolationLevel.ReadCommitted, CancellationToken ct = default)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            if (this.CurrentTx != null) throw new InvalidOperationException("A transaction is already active on this UOW instance. Use nested logic inside the same RunInTransaction call.");

            var strat = Ctx.Database.CreateExecutionStrategy();
            await strat.ExecuteAsync(async () =>
            {
                await using var efTx = await Ctx.Database.BeginTransactionAsync(iso, ct);
                this.CurrentTx = efTx;
                try
                {
                    var dbTx = efTx.GetDbTransaction();
                    await work(dbTx, ct);
                    await efTx.CommitAsync(ct);
                }
                catch
                {
                    try { await efTx.RollbackAsync(ct); } catch { /* ignore rollback errors */ }
                    throw;
                }
                finally
                {
                    this.CurrentTx = null;
                }
            });
        }

        // See interface for documentation
        public Task RunInTransactionAsync(Func<CancellationToken, Task> work, IsolationLevel iso = IsolationLevel.ReadCommitted, CancellationToken ct = default)
                => RunInTransactionAsync(async (_, c) => await work(c), iso, ct);

        // See interface for documentation
        public void RunInTransactionSynchronized(Action work, IsolationLevel iso = IsolationLevel.ReadCommitted)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            if (this.CurrentTx != null) throw new InvalidOperationException("A transaction is already active on this UOW instance. Use nested logic inside the same RunInTransaction call.");
            this._sync.Wait();
            try
            {
                var strat = Ctx.Database.CreateExecutionStrategy();
                strat.Execute(() =>
                {
                    using var efTx = Ctx.Database.BeginTransaction(iso);
                    this.CurrentTx = efTx;
                    try
                    {
                        work();
                        efTx.Commit();
                    }
                    catch (Exception ex)
                    {
                        try { efTx.Rollback(); } catch { }
                        throw new InvalidOperationException($"Transaction failed (iso={iso}). See inner exception for root cause.", ex);
                    }
                    finally
                    {
                        this.CurrentTx = null;
                    }
                });
            }
            finally
            {
                this._sync.Release();
            }
        }

        #endregion

        #region SQL in transactions
        // See interface for documentation
        public async Task ExecSqlScriptAsync(string scriptContent, bool useTransaction = false, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(scriptContent)) return;
            var scripts = ScriptSplitter(scriptContent).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (scripts.Count == 0) return;
            if (!useTransaction)
            {
                foreach (var sql in scripts)
                    await ExecuteNonQueryAsync(sql, null, ct);
                return;
            }
            await RunInTransactionAsync(async (_, c) =>
            {
                foreach (var sql in scripts)
                    await ExecuteNonQueryAsync(sql, null, c);
            }, IsolationLevel.ReadCommitted, ct);
        }

        // See interface for documentation
        public void ExecSqlScriptSynchronized(string scriptContent, bool useTransaction = false)
        {
            if (string.IsNullOrWhiteSpace(scriptContent)) return;
            var scripts = ScriptSplitter(scriptContent).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            if (scripts.Count == 0) return;
            if (!useTransaction)
            {
                foreach (var sql in scripts)
                    _ = ExecuteNonQuerySynchronized(sql);
                return;
            }
            RunInTransactionSynchronized(() =>
            {
                foreach (var sql in scripts)
                    ExecuteNonQuerySynchronized(sql);
            });
        }

        private IEnumerable<string> ScriptSplitter(string scriptContent)
        {
            if (DbType == DatabaseType.MySql)
                return SqlScriptSplitters.SplitMySql(scriptContent);
            else if (DbType == DatabaseType.PostgreSql)
                return SqlScriptSplitters.SplitPostgres(scriptContent);
            else if (DbType == DatabaseType.SqlServer)
                return SqlScriptSplitters.SplitMsSql(scriptContent);
            throw new NotImplementedException($"Script splitting not implemented for database type {DbType}.");
        }
        #endregion

        #region command/script execution + routine wrappers

        private void ToDbParms(List<DbParmInfo>? parms, DbCommand cmd)
        {
            if (parms == null || parms.Count == 0) return;
            foreach (var param in parms)
            {
                var pa = cmd.CreateParameter();
                pa.ParameterName = param.Name;
                if (param.IsOut)
                {
                    pa.Direction = ParameterDirection.Output;
                    pa.Value = param.OutValue;
                    if (param.DbType == null)
                        throw new InvalidOperationException($"Output parameter '{param.Name}' requires DbType.");
                    pa.DbType = param.DbType.Value;
                    param.HookUpOutValue(pa);
                }
                else pa.Value = param.ObjValue;
                //We have a special case for postgres where the driver has issues with citext parameters, default for string is "text" but we expect "citext".
                //Therefore, we must pass on native polemo parameter configured for citext
                if (this.DbType == DatabaseType.PostgreSql && (param.DbType == System.Data.DbType.String || (param.DbType == null && param.ObjValue is string)) )
                    cmd.Parameters.Add(new NpgsqlParameter(pa.ParameterName, NpgsqlDbType.Citext) { Value = pa.Value, Direction = pa.Direction });
                else
                    cmd.Parameters.Add(pa);
            }
        }

        private static CommandType CalcCommandType(RoutineCallMode mode) => mode == RoutineCallMode.ProcedureName ? CommandType.StoredProcedure : CommandType.Text;


        #endregion

        #region trunc helpers

        protected string? STrunc(string? str, int maxLen = 0)
        {
            if (str == null) return null;
            if (maxLen == 0 || maxLen >= str.Length) return str;
            return str[..maxLen];
        }
        protected string STruncS(string? str, int maxLen = 0)
        {
            if (str == null) return "";
            if (maxLen == 0 || maxLen >= str.Length) return str;
            return str[..maxLen];
        }


        private static DateTime ToPgTimestamptz(DateTime dt)
        {
            return dt.Kind switch
            {
                DateTimeKind.Utc => dt,
                DateTimeKind.Local => dt.ToUniversalTime(),
                DateTimeKind.Unspecified => DateTime.SpecifyKind(dt, DateTimeKind.Utc),
                _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            };
        }

        /// <summary>
        /// PostgreSQL timestamp columns may be configured as 'with time zone'. When saving DateTime values into such columns,
        /// we ensure they are treated as UTC.
        /// </summary>
        protected virtual void NormalizeDateTimeValues()
        {
            if (DbType != DatabaseType.PostgreSql)
                return;

            Ctx.ChangeTracker.DetectChanges();

            foreach (var entry in Ctx.ChangeTracker.Entries())
            {
                foreach (var prop in entry.Properties)
                {
                    if (prop.Metadata.ClrType != typeof(DateTime) && prop.Metadata.ClrType != typeof(DateTime?))
                        continue;

                    if (prop.CurrentValue is DateTime cur)
                    {
                        var fixedValue = ToPgTimestamptz(cur);
                        prop.CurrentValue = fixedValue;
                        prop.Metadata.PropertyInfo?.SetValue(entry.Entity, fixedValue);
                    }
                }
            }
        }


        /// <summary>
        /// In case string values exceed the max length defined in a model, truncate them before saving so we don't get exceptions from the database for this issue
        /// You can argue that it's better to know about it, but in most cases it's better to just truncate and move on
        /// </summary>
        protected virtual void TruncateStringValues()
        {
            var entries = this.Ctx.ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);
            foreach (var entry in entries)
            {
                foreach (var prop in entry.Properties)
                {
                    if (prop.Metadata.ClrType == typeof(string) && prop.CurrentValue is string strVal)
                    {
                        var maxLength = prop.Metadata.GetMaxLength();
                        if (maxLength.HasValue && strVal.Length > maxLength.Value)
                            prop.CurrentValue = STrunc(strVal, maxLength.Value);
                    }
                }
            }
        }

        public IQueryable<T> SetUpRoutineQuery<T>(string schema, string routineName, List<DbParmInfo>? parameters = null) where T : class
        {
            parameters ??= [];
            var conv = new RoutineConvention(DbType);
            var call = conv.Build(schema, routineName, RoutineKind.Query, parameters, useFromSqlRaw: true);
            var cmd = Ctx.Database.GetDbConnection().CreateCommand(); //NoTE: only used for parameter handling, so transaction binding the command or open connection is not needed
            var dbParams = parameters
                .Select(p =>
                {
                    var pa = cmd.CreateParameter();
                    pa.ParameterName = p.Name;
                    pa.Value = p.ObjValue;
                    return (object)pa;
                })
                .ToArray();
            return Ctx.Set<T>().FromSqlRaw(call.Text, dbParams).AsNoTracking();
        }

        public List<T> RunRoutineQuerySynchronized<T>(string schema, string routineName, List<DbParmInfo>? parameters = null) where T : class
        {
            return SetUpRoutineQuery<T>(schema, routineName, parameters).ToList();
        }

        public async Task<List<T>> RunRoutineQueryAsync<T>(string schema, string routineName, List<DbParmInfo>? parameters = null, CancellationToken ct = default) where T : class
        {
            return await SetUpRoutineQuery<T>(schema, routineName, parameters).ToListAsync(ct);
        }

        #endregion

        #region IDisposable

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
                return;
            _disposed = true;
            if (!disposing)
                return;
            try
            {
                Ctx.Dispose();
            }
            finally
            {
                _retainedConnection?.Dispose();
                _retainedConnection = null;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion
    }

    /// <summary>
    /// Class to define database parameter information for routine calls.
    /// </summary>
    public class DbParmInfo(string name, object objValue)
    {
        public string Name { get; set; } = name;
        public object ObjValue { get; set; } = objValue;
        public bool IsOut { get; set; } = false;
        public object OutValue { get; set; } = DBNull.Value;
        public DbType? DbType { get; set; }
        private DbParameter? ParmStore { get; set; }
        public Object? GetOutValue()
        {
            if (IsOut && ParmStore != null)
                return ParmStore.Value;
            return null;
        }
        public void HookUpOutValue(DbParameter parm)
        {
            this.ParmStore = parm;
        }
    }

    // Extension method to allow treating a regular DbUow as a read-only unit of work when needed
    // Example: await Helper(uow.AsReadOnly(), ct); --Helper only needs read access, so we can pass a read-only
    public static class DbUowExtensions
    {
        public static IDbReadUow AsReadOnly(this IDbUow uow) => uow;
    }
}
