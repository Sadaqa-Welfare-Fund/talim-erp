using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerTags;

/// <summary>
/// Loads the partner, verifies the new tag set under rule A (held = the tags it carries, so a retired tag it already
/// has survives), replaces the set and records the change. The response carries the whole partner with its
/// references — the SRM write convention.
/// </summary>
public sealed class SetPartnerTagsCommandHandler(
    IPartnerRepository repository,
    IContactRepository contacts,
    IPartnerCatalogueNameResolver names,
    ITagRepository tags,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes)
    : IRequestHandler<SetPartnerTagsCommand, Result<PartnerDto>>
{
    public async ValueTask<Result<PartnerDto>> Handle(
        SetPartnerTagsCommand request, CancellationToken cancellationToken)
    {
        // GetWithReferencesAsync: SetTags diffs against the loaded links, so a partner loaded without them would re-insert
        // every held tag and fail rule A on a retired one it already carries.
        var partner = await repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: partner.TagIds, cancellationToken) is { } tagError)
        {
            return Result<PartnerDto>.Invalid(tagError);
        }

        partner.SetTags(request.TagIds);
        partner.RecordProfileUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(partner));

        await repository.UpdateAsync(partner, cancellationToken);

        // This command writes no contact, so the database still holds the truth about the primary marker.
        var primaryContact = await contacts.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var catalogueNames = await names.ResolveAsync(partner, primaryContact, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }
}
