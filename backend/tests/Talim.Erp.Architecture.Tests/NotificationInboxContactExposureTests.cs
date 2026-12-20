using System.Reflection;
using Talim.Erp.ApiContracts.Notifications.Responses;
using Talim.Erp.Notifications.Application.DTOs;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for `notification-inbox`: an inbox row carries no contact details.
///
/// <para>
/// This is the security half of the inbox, and it is the half most likely to be undone by accident. The DTO
/// carried <c>RecipientEmail</c> and <c>RecipientPhoneNumber</c> before the inbox existed, because nothing
/// consumed it and nobody had to ask what they were for. Combined with a query that took its user id from the
/// caller — which it also did — an endpoint over that shape would have returned any user's email and phone to
/// anyone who could guess an id.
/// </para>
///
/// <para>
/// The reference implementation keeps both fields on its internal DTO and drops them in the endpoint's
/// projection. That works, and it is one forgetful projection away from not working — which is why the fields
/// were removed from the record here rather than filtered on the way out, and why this test checks the record
/// rather than the JSON.
/// </para>
///
/// <para>
/// Deliberately narrow: it names the two fields it is about. A general rule — "no response carries contact
/// details" — would need a definition of what those are, and every other response in the module carries none
/// because none of them describes a person.
/// </para>
/// </summary>
public class NotificationInboxContactExposureTests
{
    private static readonly string[] ContactFieldFragments = ["Email", "Phone"];

    public static TheoryData<Type> InboxTypes() =>
        new(typeof(NotificationDto), typeof(NotificationInboxItemResponse));

    [Theory]
    [MemberData(nameof(InboxTypes))]
    public void An_inbox_row_carries_no_contact_details(Type type)
    {
        var offenders = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => ContactFieldFragments.Any(fragment =>
                property.Name.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            offenders.Count == 0,
            $"{type.Name} carries a recipient contact field. The caller *is* the recipient, so an address or a "
            + "phone number answers a question nobody asked — and it turns any scoping mistake into an "
            + "exposure of contact details rather than of message text. Offending properties:\n  "
            + string.Join("\n  ", offenders));
    }

    /// <summary>Guards against the check passing because a type was renamed out from under it.</summary>
    [Fact]
    public void The_inbox_types_still_exist_and_carry_fields()
    {
        foreach (var type in new[] { typeof(NotificationDto), typeof(NotificationInboxItemResponse) })
        {
            Assert.NotEmpty(type.GetProperties(BindingFlags.Public | BindingFlags.Instance));
        }
    }
}
