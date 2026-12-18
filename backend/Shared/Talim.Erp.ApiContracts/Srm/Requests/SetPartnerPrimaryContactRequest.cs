namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/partners/{id}/primary-contact</c> — the contact to make primary. A null
/// <c>contactId</c> clears the primary (the contact stays linked to the partner).</summary>
public sealed record SetPartnerPrimaryContactRequest(Guid? ContactId = null);
