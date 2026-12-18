namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// One action code the activity logs hold, and which entity types record it.
/// <para>
/// <c>EntityTypes</c> carries the same module names the feed's <c>entityTypes</c> filter accepts, so a client
/// compares them directly instead of translating. It is what lets a control narrow the offered actions to the
/// types a reader is already filtering by — offering an action only tasks record to somebody filtering partners
/// advertises a filter guaranteed to return nothing, which reads as "there is no blocked partner activity" when
/// the truth is "partners cannot be blocked".
/// </para>
/// <para>
/// No label. The client derives readable words from the code the same way the activity trails already do, and
/// shipping a second name from here is how the two spellings diverge.
/// </para>
/// </summary>
public sealed record InteractionActionDto(string Action, IReadOnlyList<string> EntityTypes);
