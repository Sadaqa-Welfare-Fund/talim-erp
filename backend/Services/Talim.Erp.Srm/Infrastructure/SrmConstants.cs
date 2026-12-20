namespace Talim.Erp.Srm.Infrastructure;

/// <summary>Module-wide SRM constants.</summary>
public static class SrmConstants
{
    /// <summary>The neutral reporting currency a project's frozen exchange rate multiplies toward. Fixed
    /// after data exists (USD or AUD — the choice is deferred behind this neutral name); NOT changed once
    /// projects carry rates computed against it.</summary>
    public const string SrmReportingCurrency = "USD";
}
