using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContact;

public sealed record GetContactQuery(Guid Id) : IRequest<Result<ContactDto>>;
