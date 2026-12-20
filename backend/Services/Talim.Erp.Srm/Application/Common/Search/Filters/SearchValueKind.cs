namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>What a field's values are, and so which <see cref="SearchValue"/> each value parses into.</summary>
public enum SearchValueKind
{
    /// <summary>A status name, optionally qualified <c>Type:Status</c> → <see cref="SearchStatusValue"/>.</summary>
    Status,

    /// <summary>A priority name (<c>Low</c>/<c>Medium</c>/<c>High</c>/<c>Urgent</c>) → <see cref="SearchPriorityValue"/>.
    /// </summary>
    Priority,

    /// <summary>An id → <see cref="SearchIdValue"/>.</summary>
    Id,

    /// <summary>A user id or <c>me</c> → <see cref="SearchIdValue"/> or <see cref="SearchMeValue"/>.</summary>
    UserOrMe,

    /// <summary><c>true</c>/<c>false</c> → <see cref="SearchBooleanValue"/>.</summary>
    Boolean,

    /// <summary>An ISO day <c>yyyy-MM-dd</c> → <see cref="SearchDateValue"/>.</summary>
    Date,
}
