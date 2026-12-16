using Microsoft.OData.UriParser;
using Microsoft.OData;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.OData.Edm;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EfCore.Boost.DbRepo.OData
{
    internal static class OdQueryUtil
    {
        internal static  void AddReport(List<string> report, string msg)
        {
            report.Add(msg);
        }

        internal static bool IsOrderByAllowed(OrderByClause orderBy, HashSet<string> allowed)
        {
            for (OrderByClause? clause = orderBy; clause != null; clause = clause.ThenBy)
            {
                var path = OrderByPath(clause.Expression);
                if (string.IsNullOrEmpty(path) || !allowed.Contains(path))
                    return false;
            }
            return true;
        }

        private static string? OrderByPath(SingleValueNode node)
        {
            if (node is ResourceRangeVariableReferenceNode)
                return string.Empty;

            var (source, name) = node switch
            {
                SingleValuePropertyAccessNode property => (property.Source, property.Property.Name),
                SingleValueOpenPropertyAccessNode property => (property.Source, property.Name),
                SingleComplexNode complex => (complex.Source, complex.Property.Name),
                SingleNavigationNode navigation => (navigation.Source, navigation.NavigationProperty.Name),
                SingleResourceCastNode cast => (cast.Source, cast.StructuredTypeReference.FullName()),
                _ => (null, null)
            };
            if (source == null)
                return null;

            var parent = OrderByPath(source);
            if (parent == null)
                return null;
            return parent.Length == 0 ? name : $"{parent}/{name}";
        }

        internal static void ExtractIncludePaths(IEnumerable<SelectItem> items, HashSet<string> includes, HashSet<string>? allowedSet, int maxDepth, List<string> report, string? prefix = null, int depth = 0)
        {
            if (depth >= maxDepth) { AddReport(report, "ExpandIgnored.MaxDepth"); return; }

            foreach (var si in items)
            {
                if (si is not ExpandedNavigationSelectItem ex) continue;
                if (HasAnyInnerOptions(ex)) { AddReport(report, "ExpandIgnored.InnerOptions"); continue; }

                var segs = GetNavSegments(ex.PathToNavigationProperty);
                if (segs.Count == 0) { AddReport(report, "ExpandIgnored.NoNavSegments"); continue; }

                var full = JoinPath(prefix, segs);
                if (!IsExpandAllowed(full, segs, allowedSet)) { AddReport(report, "ExpandIgnored.NotAllowed"); continue; }

                includes.Add(full);

                var nested = ex.SelectAndExpand?.SelectedItems;
                if (nested != null)
                {
                    var selectItems = nested as SelectItem[] ?? nested.ToArray();
                    if (selectItems.Any())
                        ExtractIncludePaths(selectItems, includes, allowedSet, maxDepth, report, full, depth + 1);
                }
            }
        }

        internal static bool HasAnyInnerOptions(ExpandedNavigationSelectItem ex)
        {
            // Include-mode: treat any non-trivial nested select/expand as "inner options" and ignore this expand item
            // Conservative by design; you can relax later if needed.
            var sae = ex.SelectAndExpand;
            if (sae == null) return false;
            return sae.SelectedItems.Any(si => si is not PathSelectItem);
        }

        internal static List<string> GetNavSegments(ODataExpandPath? path)
        {
            var segs = new List<string>();
            if (path == null) return segs;
            foreach (var s in path)
                if (s is NavigationPropertySegment np) segs.Add(np.NavigationProperty.Name);
            return segs;
        }

        internal static string JoinPath(string? prefix, List<string> segs)
        {
            var p = string.Join(".", segs);
            return string.IsNullOrEmpty(prefix) ? p : $"{prefix}.{p}";
        }

        internal static bool IsExpandAllowed(string fullPath, List<string> segs, HashSet<string>? allowedSet)
        {
            if (allowedSet == null || allowedSet.Count == 0) return true;
            var root = segs.Count != 0 ? segs[0] : fullPath;
            return allowedSet.Contains(root) || allowedSet.Contains(fullPath);
        }

        internal static HashSet<string>? BuildAllowSet(string[]? allowed)
        {
            if (allowed == null || allowed.Length == 0) return null;
            var set = new HashSet<string>(allowed.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
            return set.Count == 0 ? null : set;
        }

        internal static void ValidateProjection(SelectExpandQueryOption option, ODataPolicy policy, List<string>? report = null)
        {
            if (!policy.AllowSelect && !string.IsNullOrWhiteSpace(option.RawSelect))
                ProjectionViolation(report, "SelectNotAllowed", "$select is disabled by the query policy.");
            ValidateProjection(option.SelectExpandClause, policy, BuildAllowSet(policy.AllowedExpand), BuildAllowSet(policy.AllowedOrderBy),
                null, 0, report);
        }

        private static void ValidateProjection(SelectExpandClause clause, ODataPolicy policy, HashSet<string>? allowedExpand,
            HashSet<string>? allowedOrderBy, string? prefix, int depth, List<string>? report)
        {
            foreach (var item in clause.SelectedItems)
            {
                if (item is ExpandedReferenceSelectItem expanded)
                {
                    var navigationCount = expanded.PathToNavigationProperty.Count(segment => segment is NavigationPropertySegment);
                    if (!policy.AllowExpand)
                        ProjectionViolation(report, "ExpandNotAllowed.PolicyDisallow", "$expand is disabled by the query policy.");
                    if (navigationCount == 0 || navigationCount > policy.MaxExpansionDepth - depth)
                        ProjectionViolation(report, "ExpandNotAllowed.MaxDepth", "$expand exceeds the query policy.");
                    var path = ProjectionPath(prefix, expanded.PathToNavigationProperty);
                    if (allowedExpand != null && !allowedExpand.Contains(path))
                        ProjectionViolation(report, $"ExpandNotAllowed.Path:{path}", $"Expansion of '{path}' is disabled by the query policy.");
                    ValidateNestedOptions(expanded.FilterOption, expanded.OrderByOption, expanded.TopOption,
                        expanded.CountOption == true || expanded is ExpandedCountSelectItem, policy, allowedOrderBy, report);
                    if (expanded is ExpandedNavigationSelectItem navigation)
                    {
                        if (navigation.LevelsOption != null)
                            ProjectionViolation(report, "ExpandNotAllowed.Levels", "Use explicit nested expansions instead of $levels.");
                        if (navigation.SelectAndExpand is { } nested)
                            ValidateProjection(nested, policy, allowedExpand, allowedOrderBy, path, depth + navigationCount, report);
                    }
                    continue;
                }
                if (!policy.AllowSelect && item is PathSelectItem or WildcardSelectItem or NamespaceQualifiedWildcardSelectItem)
                    ProjectionViolation(report, "SelectNotAllowed", "$select is disabled by the query policy.");
                if (item is PathSelectItem selected)
                {
                    ValidateNestedOptions(selected.FilterOption, selected.OrderByOption, selected.TopOption, selected.CountOption == true,
                        policy, allowedOrderBy, report);
                    if (selected.SelectAndExpand is { } nestedSelect)
                        ValidateProjection(nestedSelect, policy, allowedExpand, allowedOrderBy,
                            ProjectionPath(prefix, selected.SelectedPath), depth, report);
                }
            }
        }

        private static void ValidateNestedOptions(FilterClause? filter, OrderByClause? orderBy, long? top, bool countRequested,
            ODataPolicy policy, HashSet<string>? allowedOrderBy, List<string>? report)
        {
            if (filter != null && !policy.AllowFilter)
                ProjectionViolation(report, "FilterNotAllowed.Nested", "Nested $filter is disabled by the query policy.");
            if (orderBy != null && (!policy.AllowOrderBy || (allowedOrderBy != null && !IsOrderByAllowed(orderBy, allowedOrderBy))))
                ProjectionViolation(report, "OrderByNotAllowed.Nested", "Nested $orderby is outside the query policy.");
            if (countRequested && !policy.AllowCount)
                ProjectionViolation(report, "CountNotAllowed.Nested", "Nested $count is disabled by the query policy.");
            if (top.HasValue && policy.MaxTop is >= 0 && top.Value > policy.MaxTop.Value)
                ProjectionViolation(report, "TopExceedsMaxTop.Nested", "Nested $top exceeds the query policy.");
        }

        private static void ProjectionViolation(List<string>? report, string code, string message)
        {
            if (report == null)
                throw new ODataException(message);
            if (!report.Contains(code))
                AddReport(report, code);
        }

        private static string ProjectionPath(string? prefix, ODataPath path)
        {
            // Keep complex-property and type-cast segments in the allowlist path.
            var localPath = string.Join(".", path.Where(segment => segment is not CountSegment).Select(segment => segment.Identifier));
            return prefix == null ? localPath : $"{prefix}.{localPath}";
        }

        internal static void ReportNestedExpandOptions(SelectExpandClause clause, List<string> report, string prefix = "")
        {
            foreach (var si in clause.SelectedItems)
            {
                if (si is not ExpandedNavigationSelectItem ex) continue;
                // Best-effort path string for reporting
                var seg = ex.PathToNavigationProperty?.FirstSegment as NavigationPropertySegment;
                var navName = seg?.NavigationProperty?.Name ?? "(unknown-nav)";
                var path = string.IsNullOrEmpty(prefix) ? navName : $"{prefix}.{navName}";
                // Nested options inside $expand
                if (ex.FilterOption != null) report.Add($"ExpandInnerFilterIgnored:{path}");
                if (ex.OrderByOption != null) report.Add($"ExpandInnerOrderByIgnored:{path}");
                if (ex.TopOption != null) report.Add($"ExpandInnerTopIgnored:{path}");
                if (ex.SkipOption != null) report.Add($"ExpandInnerSkipIgnored:{path}");
                if (ex.SelectAndExpand != null)
                {
                    // nested $select/$expand
                    report.Add($"ExpandInnerSelectExpandPresent:{path}");
                    ReportNestedExpandOptions(ex.SelectAndExpand, report, path);
                }
            }
        }
    }
}
