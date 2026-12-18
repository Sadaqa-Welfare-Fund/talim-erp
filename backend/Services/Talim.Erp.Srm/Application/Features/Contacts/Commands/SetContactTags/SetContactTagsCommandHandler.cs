using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactTags;

/// <summary>
/// Loads the contact, verifies the new tag set under rule A (held = the tags it carries, so a retired tag it already
/// has survives), replaces the set and records the change. The response carries the whole contact with its
/// references — the SRM write convention.
/// </summary>
public sealed class SetContactTagsCommandHandler(
    IContactRepository repository,
    IContactCatalogueNameResolver names,
    ITagRepository tags,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes)
    : IRequestHandler<SetContactTagsCommand, Result<ContactDto>>
{
    public async ValueTask<Result<ContactDto>> Handle(
        SetContactTagsCommand request, CancellationToken cancellationToken)
    {
        // GetWithReferencesAsync: SetTags diffs against the loaded links, so a contact loaded without them would
        // re-add every held tag instead of keeping it.
        var contact = await repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (contact is null)
        {
            return Result<ContactDto>.NotFound();
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: contact.TagIds, cancellationToken) is { } tagError)
        {
            return Result<ContactDto>.Invalid(tagError);
        }

        contact.SetTags(request.TagIds);
        contact.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(contact));

        await repository.UpdateAsync(contact, cancellationToken);

        var catalogueNames = await names.ResolveAsync(contact, cancellationToken);

        return Result<ContactDto>.Success(ContactMappers.ToDto(contact, catalogueNames));
    }
}
