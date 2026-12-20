using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// The one copy of the search projection: per searchable type, an upsert that rewrites the live source rows named
/// by <c>@ids</c> and a delete that drops the rows whose source is gone or soft-deleted. The pre-commit participant
/// runs them for the keys a unit of work touched; the rebuild runs the same text over batches of ids.
/// <para>
/// Rules every constant here obeys:
/// <list type="bullet">
///   <item>No curly brace anywhere, comments included: EF runs <c>string.Format</c> over raw SQL. An empty array is
///   <c>ARRAY[]::uuid[]</c>, never the brace literal.</item>
///   <item>The generated columns (<c>TitleNorm</c>, <c>TextNorm</c>) never appear in an insert or set list.</item>
///   <item>Arrays are aggregated with <c>ORDER BY</c>, so an unchanged set compares equal and the
///   <c>IS DISTINCT FROM</c> guard skips the write.</item>
///   <item>Table and column names are written literally, quoted PascalCase, as the EF configurations map them.</item>
/// </list>
/// </para>
/// </summary>
internal static class SearchProjectionSql
{
    /// <summary>Takes every key's transaction-scoped advisory lock in one globally ordered statement, so two units
    /// of work can never wait on each other's advisory locks in opposite orders.</summary>
    public const string LockKeys =
        """
        SELECT pg_advisory_xact_lock(c, o)
        FROM (SELECT c, o FROM unnest(@classes, @objects) AS u(c, o) ORDER BY c, o) s
        """;

    /// <summary>Takes the rebuild's session-level lock (bigint keyspace) without waiting; the result column is
    /// named <c>Value</c> for <c>SqlQueryRaw&lt;bool&gt;</c>.</summary>
    public const string TryRebuildLock =
        """
        SELECT pg_try_advisory_lock(@key) AS "Value"
        """;

    /// <summary>Releases the rebuild's session-level lock.</summary>
    public const string ReleaseRebuildLock =
        """
        SELECT pg_advisory_unlock(@key)
        """;

    private const string InsertColumns =
        """
        INSERT INTO "SearchDocuments" AS d (
            "EntityType", "EntityId", "Title", "Code", "Body", "Status", "TypeId", "Priority", "IsPaused",
            "IsBlocked", "DueAt", "ResponsibleUserId", "CountryIds", "TagIds", "PartnerId", "CampaignId",
            "ProjectId", "ContactId", "TaskId", "CreatedOnUtc", "UpdatedOnUtc")

        """;

    private const string OnConflict =
        """

        ON CONFLICT ("EntityType", "EntityId") DO UPDATE SET
            "Title" = EXCLUDED."Title",
            "Code" = EXCLUDED."Code",
            "Body" = EXCLUDED."Body",
            "Status" = EXCLUDED."Status",
            "TypeId" = EXCLUDED."TypeId",
            "Priority" = EXCLUDED."Priority",
            "IsPaused" = EXCLUDED."IsPaused",
            "IsBlocked" = EXCLUDED."IsBlocked",
            "DueAt" = EXCLUDED."DueAt",
            "ResponsibleUserId" = EXCLUDED."ResponsibleUserId",
            "CountryIds" = EXCLUDED."CountryIds",
            "TagIds" = EXCLUDED."TagIds",
            "PartnerId" = EXCLUDED."PartnerId",
            "CampaignId" = EXCLUDED."CampaignId",
            "ProjectId" = EXCLUDED."ProjectId",
            "ContactId" = EXCLUDED."ContactId",
            "TaskId" = EXCLUDED."TaskId",
            "CreatedOnUtc" = EXCLUDED."CreatedOnUtc",
            "UpdatedOnUtc" = EXCLUDED."UpdatedOnUtc"
        WHERE (d."Title", d."Code", d."Body", d."Status", d."TypeId", d."Priority", d."IsPaused", d."IsBlocked",
               d."DueAt", d."ResponsibleUserId", d."CountryIds", d."TagIds", d."PartnerId", d."CampaignId",
               d."ProjectId", d."ContactId", d."TaskId", d."CreatedOnUtc", d."UpdatedOnUtc")
            IS DISTINCT FROM
              (EXCLUDED."Title", EXCLUDED."Code", EXCLUDED."Body", EXCLUDED."Status", EXCLUDED."TypeId",
               EXCLUDED."Priority", EXCLUDED."IsPaused", EXCLUDED."IsBlocked", EXCLUDED."DueAt",
               EXCLUDED."ResponsibleUserId", EXCLUDED."CountryIds", EXCLUDED."TagIds", EXCLUDED."PartnerId",
               EXCLUDED."CampaignId", EXCLUDED."ProjectId", EXCLUDED."ContactId", EXCLUDED."TaskId",
               EXCLUDED."CreatedOnUtc", EXCLUDED."UpdatedOnUtc")
        """;

    public const string UpsertPartners =
        InsertColumns
        + """
        SELECT
            'Partners',
            s."Id",
            s."Name",
            NULL::text,
            nullif(left(concat_ws(' ',
                s."Email",
                s."Website",
                s."Phone",
                regexp_replace(s."Phone", '[^0-9+]', '', 'g'),
                s."RecommendationSummary"), 4000), ''),
            s."Status",
            s."PartnerTypeId",
            NULL::text,
            NULL::boolean,
            NULL::boolean,
            NULL::timestamptz,
            NULL::uuid,
            coalesce((SELECT array_agg(c."CountryId" ORDER BY c."CountryId")
                      FROM "PartnerCountries" c WHERE c."PartnerId" = s."Id"), ARRAY[]::uuid[]),
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "PartnerTags" t WHERE t."PartnerId" = s."Id"), ARRAY[]::uuid[]),
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Partners" s
        WHERE s."Id" = ANY(@ids)
        """
        + OnConflict;

    public const string DeletePartners =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Partners' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Partners" s WHERE s."Id" = d."EntityId")
        """;

    public const string UpsertContacts =
        InsertColumns
        + """
        SELECT
            'Contacts',
            s."Id",
            s."Name",
            NULL::text,
            nullif(left(concat_ws(' ',
                s."JobTitle",
                s."Email",
                (SELECT string_agg(e, ' ') FROM jsonb_array_elements_text(s."AdditionalEmails") e),
                s."Phone",
                s."Whatsapp",
                (SELECT string_agg(p, ' ') FROM jsonb_array_elements_text(s."AdditionalPhones") p),
                regexp_replace(s."Phone", '[^0-9+]', '', 'g'),
                regexp_replace(s."Whatsapp", '[^0-9+]', '', 'g'),
                (SELECT string_agg(regexp_replace(p, '[^0-9+]', '', 'g'), ' ')
                 FROM jsonb_array_elements_text(s."AdditionalPhones") p)), 4000), ''),
            CASE WHEN s."IsActive" THEN 'Active' ELSE 'Inactive' END,
            NULL::uuid,
            NULL::text,
            NULL::boolean,
            NULL::boolean,
            NULL::timestamptz,
            NULL::uuid,
            array_remove(ARRAY[s."CountryId"], NULL),
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "ContactTags" t WHERE t."ContactId" = s."Id"), ARRAY[]::uuid[]),
            s."PartnerId",
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Contacts" s
        WHERE s."Id" = ANY(@ids)
        """
        + OnConflict;

    public const string DeleteContacts =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Contacts' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Contacts" s WHERE s."Id" = d."EntityId")
        """;

    public const string UpsertCampaigns =
        InsertColumns
        + """
        SELECT
            'Campaigns',
            s."Id",
            s."Name",
            NULL::text,
            nullif(left(concat_ws(' ', s."Description"), 4000), ''),
            s."Status",
            s."CampaignTypeId",
            NULL::text,
            NULL::boolean,
            NULL::boolean,
            NULL::timestamptz,
            s."ManagerUserId",
            ARRAY[]::uuid[],
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "CampaignTags" t WHERE t."CampaignId" = s."Id"), ARRAY[]::uuid[]),
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Campaigns" s
        WHERE s."Id" = ANY(@ids)
        """
        + OnConflict;

    public const string DeleteCampaigns =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Campaigns' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Campaigns" s WHERE s."Id" = d."EntityId")
        """;

    public const string UpsertProjects =
        InsertColumns
        + """
        SELECT
            'Projects',
            s."Id",
            s."Title",
            s."Code",
            nullif(left(concat_ws(' ', s."Description"), 4000), ''),
            s."Status",
            s."ProjectTypeId",
            s."Priority",
            s."IsPaused",
            NULL::boolean,
            NULL::timestamptz,
            s."ManagerUserId",
            ARRAY[s."CountryId"],
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "ProjectTags" t WHERE t."ProjectId" = s."Id"), ARRAY[]::uuid[]),
            s."PartnerId",
            s."CampaignId",
            NULL::uuid,
            NULL::uuid,
            NULL::uuid,
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Projects" s
        WHERE s."Id" = ANY(@ids)
        """
        + OnConflict;

    public const string DeleteProjects =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Projects' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Projects" s WHERE s."Id" = d."EntityId")
        """;

    public const string UpsertTasks =
        InsertColumns
        + """
        SELECT
            'Tasks',
            s."Id",
            s."Title",
            NULL::text,
            nullif(left(concat_ws(' ', s."Description"), 4000), ''),
            s."Status",
            s."TaskTypeId",
            s."Priority",
            NULL::boolean,
            s."IsBlocked",
            s."DueAt",
            s."AssigneeUserId",
            ARRAY[]::uuid[],
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "TaskTags" t WHERE t."TaskItemId" = s."Id"), ARRAY[]::uuid[]),
            s."PartnerId",
            s."CampaignId",
            s."ProjectId",
            s."ContactId",
            NULL::uuid,
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Tasks" s
        WHERE s."Id" = ANY(@ids)
        """
        + OnConflict;

    public const string DeleteTasks =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Tasks' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Tasks" s WHERE s."Id" = d."EntityId")
        """;

    public const string UpsertNotes =
        InsertColumns
        + """
        SELECT
            'Notes',
            s."Id",
            left(regexp_replace(btrim(s."Body"), '\s+', ' ', 'g'), 120),
            NULL::text,
            nullif(left(concat_ws(' ', s."Body"), 4000), ''),
            NULL::text,
            NULL::uuid,
            NULL::text,
            NULL::boolean,
            NULL::boolean,
            NULL::timestamptz,
            s."AuthorUserId",
            ARRAY[]::uuid[],
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "NoteTags" t WHERE t."NoteId" = s."Id"), ARRAY[]::uuid[]),
            s."PartnerId",
            s."CampaignId",
            s."ProjectId",
            s."ContactId",
            s."TaskId",
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Notes" s
        WHERE s."Id" = ANY(@ids) AND NOT s."IsDeleted"
        """
        + OnConflict;

    public const string DeleteNotes =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Notes' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Notes" s WHERE s."Id" = d."EntityId" AND NOT s."IsDeleted")
        """;

    public const string UpsertDocuments =
        InsertColumns
        + """
        SELECT
            'Documents',
            s."Id",
            s."Title",
            NULL::text,
            nullif(left(concat_ws(' ', s."Description", s."OriginalFileName"), 4000), ''),
            NULL::text,
            s."DocumentTypeId",
            NULL::text,
            NULL::boolean,
            NULL::boolean,
            NULL::timestamptz,
            s."UploadedByUserId",
            ARRAY[]::uuid[],
            coalesce((SELECT array_agg(t."TagId" ORDER BY t."TagId")
                      FROM "DocumentTags" t WHERE t."DocumentId" = s."Id"), ARRAY[]::uuid[]),
            s."PartnerId",
            s."CampaignId",
            s."ProjectId",
            s."ContactId",
            s."TaskId",
            s."CreatedOnUtc",
            coalesce(s."LastModifiedOnUtc", s."CreatedOnUtc")
        FROM "Documents" s
        WHERE s."Id" = ANY(@ids) AND NOT s."IsDeleted"
        """
        + OnConflict;

    public const string DeleteDocuments =
        """
        DELETE FROM "SearchDocuments" d
        WHERE d."EntityType" = 'Documents' AND d."EntityId" = ANY(@ids)
          AND NOT EXISTS (SELECT 1 FROM "Documents" s WHERE s."Id" = d."EntityId" AND NOT s."IsDeleted")
        """;

    /// <summary>Both statements for every searchable module, keyed by the module whose rows they write.</summary>
    public static IReadOnlyDictionary<SrmModule, (string Upsert, string Delete)> ByType { get; } =
        new Dictionary<SrmModule, (string Upsert, string Delete)>
        {
            [SrmModule.Partners] = (UpsertPartners, DeletePartners),
            [SrmModule.Contacts] = (UpsertContacts, DeleteContacts),
            [SrmModule.Campaigns] = (UpsertCampaigns, DeleteCampaigns),
            [SrmModule.Projects] = (UpsertProjects, DeleteProjects),
            [SrmModule.Tasks] = (UpsertTasks, DeleteTasks),
            [SrmModule.Notes] = (UpsertNotes, DeleteNotes),
            [SrmModule.Documents] = (UpsertDocuments, DeleteDocuments),
        };
}
