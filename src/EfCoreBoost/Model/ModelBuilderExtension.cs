using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using static EfCore.Boost.Model.Attributes.EfForeignKeyAttributes;

namespace EfCore.Boost.Model
{
    public static class ModelBuilderExtension
    {
        /// <summary>
        /// Call this in every model builder, this maps columns and sets appropriate db-types as needed for each database flavor.
        /// For MySql schema will be built into the table name (since not supported by Mysql)
        /// For Postgres we switch from using nvarchar(x) to citext
        /// For Postgres we also need to unify usage of DateTime -> DateTime will be "timestamp with time zone"
        /// </summary>
        /// <param name="modelBuilder"></param>
        /// <param name="ctx"></param>
        /// <param name="defaultSchema">Schema attribute will override this one if empty defaults to each db flavor normally uses i.e. 'dbo' for mssql.</param>
        public static void ApplyEfBoostConventions( this ModelBuilder modelBuilder,DbContext ctx,string? defaultSchema = null  )
        {
            var provider = ctx.Database.ProviderName ?? string.Empty;
            var isPg = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase);
            if (isPg)
            {
                modelBuilder.HasPostgresExtension("citext");
                modelBuilder.HasPostgresExtension("pgcrypto");
                ApplyPostgresCitext(modelBuilder);
                ApplyPostgresDateTimeFix(modelBuilder);
            }
            // For our custom attributes for schema and database generated guids:
            modelBuilder.ApplyViewKeyConvention();
            // Schema + table mapping
            modelBuilder.ApplySchemaAndViewMapping(ctx, defaultSchema);
            // Column attributes, string-lengths, DbGuid, DbAutoUid etc
            modelBuilder.ApplyBoostColumnConventions(ctx);
            // Restrict ordinary relationships by default while preserving explicit delete behavior.
            modelBuilder.DisableAllCascadeDeletes();
        }

        private static void ApplyPostgresCitext(ModelBuilder modelBuilder)
        {
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
                foreach (var prop in entity.GetProperties())
                {
                    if (prop.ClrType != typeof(string)) continue;
                    if (!string.IsNullOrEmpty(prop.GetColumnType())) continue;
                    prop.SetColumnType("citext");
                }
        }

        internal static void ApplyPostgresDateTimeFix(this ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var clr = entityType.ClrType;
                if (Attribute.IsDefined(clr, typeof(ViewKeyAttribute), false) || (entityType.GetViewName() != null && entityType.GetTableName() == null))
                    continue; // skip views
                foreach (var property in entityType.GetProperties())
                {
                    if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                        property.SetColumnType("timestamp with time zone");
                }
            }
        }

        /// <summary>
        /// Defaults ordinary relationships to restriction. Dependent-navigation attributes take precedence over explicit EF
        /// configuration. Ownership relationships retain EF's configured behavior.
        /// </summary>
        /// <param name="modelBuilder"></param>
        internal static void DisableAllCascadeDeletes(this ModelBuilder modelBuilder)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
                foreach (var fk in entityType.GetForeignKeys())
                {
                    if (fk.IsOwnership)
                        continue;
                    var nav = fk.DependentToPrincipal?.PropertyInfo;
                    if (nav?.IsDefined(typeof(NoCascadeDeleteAttribute), inherit: true) == true)
                        EfBoostPropertyConfiguration.ApplyNoCascadeDelete(fk);
                    else if (nav?.IsDefined(typeof(CascadeDeleteAttribute), inherit: true) == true)
                        EfBoostPropertyConfiguration.ApplyCascadeDelete(fk);
                    else if ((fk as IConventionForeignKey)?.GetDeleteBehaviorConfigurationSource() is not
                        (ConfigurationSource.Explicit or ConfigurationSource.DataAnnotation))
                        fk.DeleteBehavior = DeleteBehavior.Restrict;
                }
        }
    }
}
