namespace Talim.Erp.SharedKernel.Catalogues;

/// <summary>
/// A catalogue value: a stable <see cref="Id"/> (the persisted/validated/serialised identity — the
/// SmartEnum code) plus a human <see cref="DisplayName"/>. Every catalogue SmartEnum implements this so the
/// catalogue registry and endpoint can treat them uniformly.
/// </summary>
public interface ICatalogue
{
    /// <summary>Stable id — the SmartEnum code/name (e.g. "Low", "Draft"); the value commands accept.</summary>
    string Id { get; }

    /// <summary>Human label for display (e.g. "Low", "Draft").</summary>
    string DisplayName { get; }
}
