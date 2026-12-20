using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;

namespace Talim.Erp.Srm.Application.UnitTests;

// Paging validation for the partners list. The offset guard turns an int-overflowing page range into a
// 400 (validation error) instead of a query-time 500.
public class ListPartnersQueryValidatorTests
{
    private readonly ListPartnersQueryValidator _validator = new();

    private ValidationResult Validate(ListPartnersQuery query) => _validator.Validate(query);

    [Fact]
    public void NormalPaging_Passes()
    {
        var result = Validate(new ListPartnersQuery(PageNumber: 1, PageSize: 20));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void OffsetOverflow_FailsOnPageNumber()
    {
        // (21_474_838 - 1) * 100 = 2_147_483_700 > int.MaxValue → would wrap negative before Skip(...)
        var result = Validate(new ListPartnersQuery(PageNumber: 21_474_838, PageSize: 100));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ListPartnersQuery.PageNumber));
    }

    [Fact]
    public void OffsetJustUnderLimit_Passes()
    {
        // (21_474_837 - 1) * 100 = 2_147_483_600 <= int.MaxValue
        var result = Validate(new ListPartnersQuery(PageNumber: 21_474_837, PageSize: 100));

        Assert.True(result.IsValid);
    }
}
