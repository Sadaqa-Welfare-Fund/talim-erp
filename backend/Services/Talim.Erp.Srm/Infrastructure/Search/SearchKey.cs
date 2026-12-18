using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>One searchable record whose <c>SearchDocuments</c> row must be re-projected: the module it belongs to
/// and its root id.</summary>
public readonly record struct SearchKey(SrmModule Type, Guid Id);
