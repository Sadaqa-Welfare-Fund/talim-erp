using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerApproval;

/// <summary>
/// Loads the partner and routes the target gate state to the aggregate's guarded approve/revoke method,
/// stamping the current user (null until the User mirror resolves it) and time. Persists and returns the
/// updated DTO.
/// </summary>
public sealed class SetPartnerApprovalCommandHandler(
    IPartnerRepository repository, IContactRepository contacts, TimeProvider timeProvider,
    ICurrentUserContext currentUser, IPartnerCatalogueNameResolver names)
    : IRequestHandler<SetPartnerApprovalCommand, Result<PartnerDto>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public async ValueTask<Result<PartnerDto>> Handle(SetPartnerApprovalCommand request, CancellationToken cancellationToken)
    {
        var partner = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        var now = _timeProvider.GetUtcNow();
        var actor = _currentUser.LocalUserId;

        if (request.Approved)
        {
            partner.ApproveForNewProjects(now, actor, request.Reason);
        }
        else
        {
            partner.RevokeApprovalForNewProjects(now, actor, request.Reason);
        }

        await _repository.UpdateAsync(partner, cancellationToken);

        // An approval change writes no contact, so the marker's database state is current.
        var primaryContact = await contacts.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var catalogueNames = await names.ResolveAsync(partner, primaryContact, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }
}
