using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionActions;

/// <summary>
/// The action codes the activity logs hold, so a client filtering the feed by action can offer values that
/// exist rather than ask a user to type one.
/// <para>
/// <strong>No parameters, and the absence is the decision.</strong> This describes the vocabulary, not the feed
/// in view. A code recorded once and never since is still a legal filter value, so narrowing the catalogue by a
/// window or an actor would make a control's contents depend on filters the reader has not chosen yet — and
/// would silently stop offering an old action at exactly the moment somebody is looking for it.
/// </para>
/// </summary>
public sealed record GetInteractionActionsQuery
    : IRequest<Result<IReadOnlyList<InteractionActionDto>>>;
