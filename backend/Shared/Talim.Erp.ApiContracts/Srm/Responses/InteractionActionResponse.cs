namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// One action code the activity logs hold, and the entity types recording it.
/// <para>
/// <c>entityTypes</c> uses the same vocabulary as the feed's <c>?entityTypes=</c> filter, so a client narrowing
/// the offered actions to the types it is already filtering by compares the two directly.
/// </para>
/// <para>
/// No display label: the code is the value, and the client derives readable words from it the same way it labels
/// an entry's action. Shipping a second spelling from here is how the two diverge.
/// </para></summary>
public sealed record InteractionActionResponse(string Action, IReadOnlyList<string> EntityTypes);
