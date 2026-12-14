using System;
using System.Reflection;
using EfCore.Boost.Model.Attributes;
using Microsoft.EntityFrameworkCore;
namespace EfCore.Boost.Model
{
    public static class SchemaExtensions
    {
        /// <summary>
        /// Applies provider-aware table and view names from Boost attributes and Fluent configuration.
        /// MySQL: uses "schema_name" for both tables and views (no real schema).
        /// SQL Server / PostgreSQL: uses schema + table/view names.
        /// </summary>
        public static void ApplySchemaAndViewMapping(this ModelBuilder modelBuilder, DbContext ctx, string? defaultSchema = null)
        {
            var provider = ctx.Database.ProviderName ?? string.Empty;
            var isMySql = provider.Contains("MySql", StringComparison.OrdinalIgnoreCase);
            var isNpgsql = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase);
            var isSqlServer = provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase);

            // Default schema per provider if caller didn’t specify
            if (string.IsNullOrEmpty(defaultSchema))
            {
                if (isSqlServer) defaultSchema = "dbo";
                else if (isNpgsql) defaultSchema = "public";
                else defaultSchema = null; // MySQL etc.
            }

            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                var clr = entity.ClrType;
                if (clr == null) continue;

                var isAttributedView = clr.IsDefined(typeof(ViewKeyAttribute), inherit: false);
                var schemaAttr = clr.GetCustomAttribute<DbSchemaAttribute>();
                var fluentSchema = entity.FindAnnotation(EfBoostAnnotationNames.DbSchema)?.Value as string;
                var fluentTable = entity.FindAnnotation(EfBoostAnnotationNames.DbTableName)?.Value as string;
                var viewName = entity.GetViewName();
                if (isAttributedView || viewName != null)
                {
                    var schema = schemaAttr?.Schema ?? entity.GetViewSchema() ?? fluentSchema ?? defaultSchema;
                    var name = schemaAttr?.Table ?? viewName ?? fluentTable ?? clr.Name;
                    entity.SetViewName(isMySql && !string.IsNullOrEmpty(schema) ? $"{schema}_{name}" : name);
                    entity.SetViewSchema(isMySql ? null : schema);
                    if (isAttributedView)
                    {
                        entity.SetTableName(null);
                        entity.SetSchema(null);
                    }
                    if (entity.GetTableName() == null || (schemaAttr == null && fluentTable == null))
                        continue;
                }

                var tableSchema = schemaAttr?.Schema ?? fluentSchema ?? defaultSchema;
                var tableName = schemaAttr?.Table ?? fluentTable ?? clr.Name;
                entity.SetTableName(isMySql && !string.IsNullOrEmpty(tableSchema) ? $"{tableSchema}_{tableName}" : tableName);
                entity.SetSchema(isMySql ? null : tableSchema);
            }
        }
    }
}
