using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;

/// <summary>One contact within a create submission. The slice's own shape, deliberately not the wire's — the
/// endpoint translates between them so neither is bent to suit the other.</summary>
public sealed record CreateContactItem(
    string Name,
    string? ContactType = null,
    string? Email = null,
    string? Phone = null,
    Guid? CountryId = null,
    Guid? CityId = null,
    string? JobTitle = null,
    string? Whatsapp = null,
    string? EmergencyContact = null,
    string? PreferredChannel = null,
    IReadOnlyList<Guid>? LanguageIds = null,
    IReadOnlyList<string>? AdditionalEmails = null,
    IReadOnlyList<string>? AdditionalPhones = null,
    Guid? PartnerId = null,
    IReadOnlyList<Guid>? TagIds = null);

/// <summary>
/// Creates one or more contacts, each from its required core plus the optional profile.
/// <para>
/// This slice owns its own inbound shape rather than sharing one with the update: the two are on divergent
/// paths — <c>PreferredChannel</c> is restricted here to <c>Email</c> or <c>Phone</c>, the two channels every
/// contact carries, where the update accepts all three. A contact is always born active; activeness is not a
/// create input and moves only through the set-active endpoint.
/// </para>
/// <para>
/// <strong>All-or-nothing.</strong> Either every entry in <see cref="Contacts"/> is created or none is. A
/// single contact uses the same shape as a batch of several — there is no separate single-create operation.
/// </para>
/// </summary>
public sealed record CreateContactCommand(IReadOnlyList<CreateContactItem> Contacts)
    : IRequest<Result<IReadOnlyList<ContactDto>>>, ITransactional;
