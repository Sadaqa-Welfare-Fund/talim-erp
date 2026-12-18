using System.Globalization;
using Ardalis.Result;
using Ardalis.SmartEnum;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

/// <summary>
/// Validates and parses the raw filter tree into a <see cref="SearchFilter"/> (spec §4.1–4.2). Every invalid input is
/// a validation error with the house path (<c>Filter.Conditions[2].Values[0]</c>), never an exception and never
/// silently ignored; every error is reported, not just the first. Stateless: the validator runs it for the 400s and
/// the handler runs it for the model.
/// </summary>
public static class SearchFilterParser
{
    /// <summary>The root of every error path.</summary>
    public const string Root = nameof(SearchRecordsQuery.Filter);

    /// <summary>The most errors one parse reports; past it, collection stops (the response stays bounded).</summary>
    public const int MaxErrors = 50;

    private const string DateFormat = "yyyy-MM-dd";
    private const string Me = "me";

    private static readonly string ValidFields = string.Join(", ", SmartEnum<SearchField>.List.Select(f => f.Name));

    /// <summary>No filter (<c>null</c>) parses to <c>null</c>.</summary>
    public static Result<SearchFilter?> Parse(SearchFilterInput? input)
    {
        if (input is null)
        {
            return Result<SearchFilter?>.Success(null);
        }

        var parser = new Run();
        var filter = parser.Filter(input, Root, allowGroups: true);

        if (parser.FieldConditions > SearchFilter.MaxFieldConditions)
        {
            parser.Error(
                $"{Root}.{nameof(SearchFilterInput.Conditions)}",
                $"A filter may hold at most {SearchFilter.MaxFieldConditions} field conditions, counting those inside "
                + $"groups; this one holds {parser.FieldConditions}.");
        }

        return parser.Errors.Count > 0 || filter is null
            ? Result<SearchFilter?>.Invalid(parser.Errors)
            : Result<SearchFilter?>.Success(filter);
    }

    /// <summary>One parse: collects every error and counts field conditions across the whole tree.</summary>
    private sealed class Run
    {
        public List<ValidationError> Errors { get; } = [];

        public int FieldConditions { get; private set; }

        /// <summary>Records an error, up to <see cref="MaxErrors"/>; the rest are dropped so the 400 stays bounded.
        /// </summary>
        public void Error(string path, string message)
        {
            if (Errors.Count < MaxErrors)
            {
                Errors.Add(new ValidationError { Identifier = path, ErrorMessage = message });
            }
        }

        public SearchFilter? Filter(SearchFilterInput input, string path, bool allowGroups)
        {
            var match = Match(input.Match, $"{path}.{nameof(SearchFilterInput.Match)}");

            var conditionsPath = $"{path}.{nameof(SearchFilterInput.Conditions)}";
            if (input.Conditions is null or { Count: 0 })
            {
                Error(conditionsPath, "A filter must contain at least one condition.");
                return null;
            }

            // Bounded before the walk: every valid condition (a field, or a group of at least one field) holds at
            // least one field condition, so a longer list can never be valid, and walking a huge list of empty
            // entries would cost memory and an error per entry.
            if (input.Conditions.Count > SearchFilter.MaxFieldConditions)
            {
                Error(conditionsPath,
                    $"A filter may hold at most {SearchFilter.MaxFieldConditions} field conditions, counting those "
                    + $"inside groups; this list holds {input.Conditions.Count} conditions.");
                return null;
            }

            var conditions = new List<SearchCondition>(input.Conditions.Count);
            for (var i = 0; i < input.Conditions.Count; i++)
            {
                var condition = Condition(input.Conditions[i], $"{conditionsPath}[{i}]", allowGroups);
                if (condition is not null)
                {
                    conditions.Add(condition);
                }
            }

            return match is null || conditions.Count != input.Conditions.Count
                ? null
                : new SearchFilter(match.Value, conditions);
        }

        private SearchMatch? Match(string? raw, string path)
        {
            if (string.Equals(raw, "all", StringComparison.OrdinalIgnoreCase))
            {
                return SearchMatch.All;
            }

            if (string.Equals(raw, "any", StringComparison.OrdinalIgnoreCase))
            {
                return SearchMatch.Any;
            }

            Error(path, raw is null
                ? "match is required: all or any."
                : $"Unknown match '{SearchFilterEcho.Echo(raw)}'. Valid values: all, any.");
            return null;
        }

        private SearchCondition? Condition(SearchConditionInput? input, string path, bool allowGroups)
        {
            if (input is null)
            {
                Error(path, "A condition must not be null.");
                return null;
            }

            var isField = input.Field is not null || input.Operator is not null || input.Values is not null;
            var isGroup = input.Group is not null;

            if (isField && isGroup)
            {
                Error(path, "A condition is either a field condition (field, operator, values) or a group, not both.");
                return null;
            }

            if (!isField && !isGroup)
            {
                Error(path, "A condition must be either a field condition (field, operator, values) or a group.");
                return null;
            }

            if (isGroup)
            {
                var groupPath = $"{path}.{nameof(SearchConditionInput.Group)}";
                if (!allowGroups)
                {
                    Error(groupPath, "A group cannot contain a group: only one level of grouping is allowed.");
                    return null;
                }

                var group = Filter(input.Group!, groupPath, allowGroups: false);
                return group is null ? null : new SearchGroupCondition(group);
            }

            FieldConditions++;
            return FieldCondition(input, path);
        }

        private SearchFieldCondition? FieldCondition(SearchConditionInput input, string path)
        {
            SearchField? field = null;
            var fieldPath = $"{path}.{nameof(SearchConditionInput.Field)}";
            if (input.Field is null)
            {
                Error(fieldPath, $"field is required. Valid fields: {ValidFields}.");
            }
            else if (!SmartEnum<SearchField>.TryFromName(input.Field, ignoreCase: true, out field))
            {
                Error(fieldPath, $"Unknown field '{SearchFilterEcho.Echo(input.Field)}'. Valid fields: {ValidFields}.");
            }

            var operatorPath = $"{path}.{nameof(SearchConditionInput.Operator)}";
            SearchOperator? op = null;
            if (input.Operator is null)
            {
                Error(operatorPath, "operator is required.");
            }
            else if (!SearchOperatorNames.TryParse(input.Operator, out var parsed))
            {
                Error(operatorPath, $"Unknown operator '{SearchFilterEcho.Echo(input.Operator)}'.");
            }
            else if (field is not null && !field.Allows(parsed))
            {
                Error(operatorPath,
                    $"Operator '{SearchFilterEcho.Echo(input.Operator)}' is not allowed on field '{field.Name}'. Allowed: "
                    + $"{string.Join(", ", field.Operators.Select(o => o.WireName()))}.");
            }
            else
            {
                op = parsed;
            }

            if (field is null || op is null)
            {
                return null;
            }

            var values = Values(field, op.Value, input.Values ?? [], $"{path}.{nameof(SearchConditionInput.Values)}");
            return values is null ? null : new SearchFieldCondition(field, op.Value, values);
        }

        private List<SearchValue>? Values(
            SearchField field, SearchOperator op, IReadOnlyList<string?> raw, string path)
        {
            if (raw.Count > SearchFilter.MaxValues)
            {
                Error(path, $"A condition may hold at most {SearchFilter.MaxValues} values; this one holds {raw.Count}.");
                return null;
            }

            var countError = op switch
            {
                SearchOperator.In or SearchOperator.NotIn or SearchOperator.All when raw.Count == 0 =>
                    $"Operator '{op.WireName()}' needs at least one value.",
                SearchOperator.IsEmpty or SearchOperator.IsNotEmpty when raw.Count != 0 =>
                    $"Operator '{op.WireName()}' takes no values.",
                SearchOperator.Is or SearchOperator.Before or SearchOperator.After when raw.Count != 1 =>
                    $"Operator '{op.WireName()}' takes exactly one value.",
                SearchOperator.Between when raw.Count != 2 =>
                    "Operator 'between' takes exactly two values: the first and the last day.",
                _ => null,
            };
            if (countError is not null)
            {
                Error(path, countError);
                return null;
            }

            var values = new List<SearchValue>(raw.Count);
            for (var j = 0; j < raw.Count; j++)
            {
                var value = Value(field, raw[j], $"{path}[{j}]");
                if (value is not null)
                {
                    values.Add(value);
                }
            }

            if (values.Count != raw.Count)
            {
                return null;
            }

            if (op == SearchOperator.Between
                && values is [SearchDateValue first, SearchDateValue last]
                && first.Date > last.Date)
            {
                Error(path, "The first day of 'between' must not be after the last day.");
                return null;
            }

            return values;
        }

        private SearchValue? Value(SearchField field, string? raw, string path)
        {
            if (raw is null)
            {
                Error(path, "A value must not be null.");
                return null;
            }

            SearchValue? value = field.ValueKind switch
            {
                SearchValueKind.Id => Guid.TryParse(raw, out var id) ? new SearchIdValue(id) : null,
                SearchValueKind.UserOrMe when string.Equals(raw, Me, StringComparison.OrdinalIgnoreCase) =>
                    SearchMeValue.Instance,
                SearchValueKind.UserOrMe => Guid.TryParse(raw, out var user) ? new SearchIdValue(user) : null,
                SearchValueKind.Boolean => bool.TryParse(raw, out var flag) ? new SearchBooleanValue(flag) : null,
                SearchValueKind.Date => DateOnly.TryParseExact(
                    raw, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                    ? new SearchDateValue(day)
                    : null,
                SearchValueKind.Priority => SearchPriorityCatalog.Names.FirstOrDefault(
                        p => string.Equals(p, raw, StringComparison.OrdinalIgnoreCase)) is { } priority
                    ? new SearchPriorityValue(priority)
                    : null,
                SearchValueKind.Status => Status(field, raw, path),
                _ => null,
            };

            if (value is null && field.ValueKind != SearchValueKind.Status)
            {
                var echo = SearchFilterEcho.Echo(raw);
                Error(path, field.ValueKind switch
                {
                    SearchValueKind.Id => $"'{echo}' is not a valid id.",
                    SearchValueKind.UserOrMe => $"'{echo}' is not a valid user id or 'me'.",
                    SearchValueKind.Boolean => $"'{echo}' is not a boolean: use true or false.",
                    SearchValueKind.Date => $"'{echo}' is not a day in the {DateFormat} format.",
                    SearchValueKind.Priority =>
                        $"'{echo}' is not a priority. Valid priorities: {string.Join(", ", SearchPriorityCatalog.Names)}.",
                    _ => $"'{echo}' is not a valid value for field '{field.Name}'.",
                });
            }

            return value;
        }

        private SearchStatusValue? Status(SearchField field, string raw, string path)
        {
            if (SearchStatusCatalog.TryResolve(raw, field.ApplicableTypes, out var status, out var error))
            {
                return status;
            }

            Error(path, error!);
            return null;
        }
    }
}
