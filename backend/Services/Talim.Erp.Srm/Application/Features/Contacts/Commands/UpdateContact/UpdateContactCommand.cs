using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;

/// <summary>
/// Full-replace update of a contact: the supplied values become the contact's complete state, and an omitted
/// optional value clears it. Carries the target <c>Id</c>.
/// <para>
/// There is one edit surface, not several. A partner's edit is sliced because its assessment is a different
/// author's statement about it; a contact has no second author — every field here states what the contact is.
/// </para>
/// <para>
/// <c>PreferredChannel</c> is optional, like at create, and accepts all three channels — an absent value clears
/// the preference. Lifecycle status is not settable here; it travels through the status endpoint.
/// </para>
/// </summary>
public sealed record UpdateContactCommand(
    Guid Id,
    string Name,
    string? PreferredChannel = null,
    string? ContactType = null,
    string? Email = null,
    string? Phone = null,
    Guid? CountryId = null,
    Guid? CityId = null,
    string? JobTitle = null,
    string? Whatsapp = null,
    string? EmergencyContact = null,
    IReadOnlyList<Guid>? LanguageIds = null,
    IReadOnlyList<string>? AdditionalEmails = null,
    IReadOnlyList<string>? AdditionalPhones = null,
    Guid? PartnerId = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<ContactDto>>, ITransactional;
