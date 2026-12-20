using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.SetTaskBlock;

/// <summary>Flips the block flag. <c>IsBlocked = true</c> blocks with an optional reason; <c>false</c> unblocks
/// (reason ignored). Its own command rather than a status target, because blocking is the other axis.</summary>
public sealed record SetTaskBlockCommand(Guid Id, bool IsBlocked, string? Reason = null)
    : IRequest<Result<TaskDto>>, ITransactional;
