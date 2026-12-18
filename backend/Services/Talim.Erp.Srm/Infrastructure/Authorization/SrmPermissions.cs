namespace Talim.Erp.Srm.Infrastructure.Authorization;

/// <summary>Permission keys the Partner module enforces. Single source shared by the manifest and endpoints.</summary>
public static class SrmPermissions
{
    public const string Access = "srm.access";

    public static class Partners
    {
      public const string Read = "srm:partners.read";
      public const string Manage = "srm:partners.manage";
    }

    public static class Contacts
    {
      public const string Read = "srm:contacts.read";
      public const string Manage = "srm:contacts.manage";
    }

    public static class Catalogues
    {
      public const string Read = "srm:catalogues.read";
      public const string Manage = "srm:catalogues.manage";
    }

    public static class Campaigns
    {
      public const string Read = "srm:campaigns.read";
      public const string Manage = "srm:campaigns.manage";
    }

    public static class Projects
    {
      public const string Read = "srm:projects.read";
      public const string Manage = "srm:projects.manage";
    }

    public static class Tasks
    {
      public const string Read = "srm:tasks.read";
      public const string Manage = "srm:tasks.manage";
    }

    /// <summary>Manage covers writing and retracting. There is no separate retract key: the author check in the
    /// handler is what decides who may retract, and a permission cannot express "only your own".</summary>
    public static class Notes
    {
      public const string Read = "srm:notes.read";
      public const string Manage = "srm:notes.manage";
    }

    /// <summary>
    /// The system-wide interaction feed. One key, and read-only: there is nothing to manage — the feed writes
    /// nothing and owns no rows, it reads the activity logs the modules already keep.
    /// <para>
    /// <strong>An auditing right, implied by nothing.</strong> The feed aggregates rows describing records a
    /// caller may not be entitled to open, so it is deliberately not granted by holding every per-resource read.
    /// The direction of that choice is the argument for it: starting narrow and widening later is additive and
    /// breaks nobody, while starting wide and narrowing later takes away access people already had.
    /// </para>
    /// </summary>
    public static class Interactions
    {
      public const string Read = "srm:interactions.read";
    }

    /// <summary>Read gates both the metadata list and the content download. They are one permission rather than
    /// two because a document's bytes are the document — being able to see that a signed MoU exists, and being
    /// able to read it, are not usefully separable rights.</summary>
    public static class Documents
    {
      public const string Read = "srm:documents.read";
      public const string Manage = "srm:documents.manage";
    }
}
