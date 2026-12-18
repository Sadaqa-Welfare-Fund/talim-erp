using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;

/// <summary>
/// The contact list query. The two catalogue filters combine their ids differently, and the difference is the
/// cardinality of the reference, not a preference:
/// <list type="bullet">
/// <item><c>LanguageIds</c> ANDs — a contact has many languages, so two ids ask for a contact who speaks both,
/// and every id added narrows.</item>
/// <item><c>CountryIds</c> is membership — a contact is in exactly one country, so ANDing two country ids is
/// unsatisfiable and would empty every multi-value page. Note this is the opposite of the partner country
/// filter, which narrows because a partner operates in many.</item>
/// </list>
/// </summary>
public sealed record ListContactsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null,
    string? ContactType = null,
    IReadOnlyList<Guid>? CountryIds = null,
    IReadOnlyList<Guid>? LanguageIds = null,
    Guid? PartnerId = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<PaginationResult<ContactListItemDto>>>;
