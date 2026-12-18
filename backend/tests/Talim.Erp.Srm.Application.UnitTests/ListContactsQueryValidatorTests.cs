using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;

namespace Talim.Erp.Srm.Application.UnitTests;

// Paging validation for the contacts list. The offset guard turns an int-overflowing page range into a
// 400 (validation error) instead of a query-time 500 — the same guard the partners list carries, and for the
// same reason: both specs compute Skip((PageNumber-1)*PageSize) in int.
public class ListContactsQueryValidatorTests
{
    private readonly ListContactsQueryValidator _validator = new();

    private ValidationResult Validate(ListContactsQuery query) => _validator.Validate(query);

    [Fact]
    public void NormalPaging_Passes()
    {
        Assert.True(Validate(new ListContactsQuery(PageNumber: 1, PageSize: 20)).IsValid);
    }

    [Fact]
    public void OffsetOverflow_FailsOnPageNumber()
    {
        // (21_474_838 - 1) * 100 = 2_147_483_700 > int.MaxValue → would wrap negative before Skip(...)
        var result = Validate(new ListContactsQuery(PageNumber: 21_474_838, PageSize: 100));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ListContactsQuery.PageNumber));
    }

    [Fact]
    public void PageNumber_BelowOne_Fails()
    {
        Assert.False(Validate(new ListContactsQuery(PageNumber: 0)).IsValid);
    }

    [Fact]
    public void PageSize_AboveHundred_Fails()
    {
        Assert.False(Validate(new ListContactsQuery(PageSize: 101)).IsValid);
    }

    [Fact]
    public void PageSize_Zero_Fails()
    {
        Assert.False(Validate(new ListContactsQuery(PageSize: 0)).IsValid);
    }
}
