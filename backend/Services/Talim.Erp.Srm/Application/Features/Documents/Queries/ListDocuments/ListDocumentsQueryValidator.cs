using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;

namespace Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;

public sealed class ListDocumentsQueryValidator : AbstractValidator<ListDocumentsQuery>
{
    public ListDocumentsQueryValidator()
    {
        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);

        // Guard the paging offset against 32-bit overflow. The spec computes Skip((PageNumber-1)*PageSize)
        // in int; a large enough PageNumber would wrap negative and fail at query time (500). Reject the
        // combination up front (400). Computed in long so the check itself can't overflow.
        RuleFor(q => q)
            .Must(q => (long)(q.PageNumber - 1) * q.PageSize <= int.MaxValue)
            .WithName(nameof(ListDocumentsQuery.PageNumber))
            .WithMessage("The requested page range is too large.");

        // The one exception to the paragraph below: tags AND, one EXISTS each, so the count is capped like a
        // record's.
        RuleFor(q => q.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);

        // Deliberately nothing on the filter ids. A filter naming something that does not exist is an empty
        // page, not an error — and the paged-query arch test constructs every query with default ids, so a
        // NotEmpty rule here would fail it.
    }
}
