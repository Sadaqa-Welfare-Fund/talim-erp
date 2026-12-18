namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One document type to create.</summary>
public sealed record CreateDocumentTypeItem(string Name, string? Description);

/// <summary>Bulk create payload — a top-level JSON array of document types. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreateDocumentTypesRequest : List<CreateDocumentTypeItem>;

/// <summary>Full replace of a document type's editable fields. There is no delete: a retired type is
/// deactivated so the documents already filed under it keep naming it.</summary>
public sealed record UpdateDocumentTypeRequest(string Name, string? Description, bool IsActive);
