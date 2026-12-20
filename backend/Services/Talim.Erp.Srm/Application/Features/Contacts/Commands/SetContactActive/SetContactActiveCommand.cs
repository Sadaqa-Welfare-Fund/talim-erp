using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactActive;

/// <summary>
/// Sets a contact's activeness. <c>IsActive</c> routes to the aggregate's idempotent <c>Activate</c>/
/// <c>Deactivate</c> — a two-state flag, the directory (Supplier) precedent, not a status machine. Activeness is
/// never set on create or edit — this is its only mutator.
/// </summary>
public sealed record SetContactActiveCommand(Guid Id, bool IsActive)
    : IRequest<Result<ContactDto>>, ITransactional;
