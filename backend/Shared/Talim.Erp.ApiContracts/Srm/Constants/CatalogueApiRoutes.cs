namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Route constants for the SRM catalogue reference data.</summary>
public static class CatalogueApiRoutes
{
    public const string List = "/api/srm/catalogues";

    /// <summary>CRUD routes for the editable Country catalogue.</summary>
    public static class Countries
    {
        public const string Base = "/api/srm/catalogues/countries";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable Language catalogue.</summary>
    public static class Languages
    {
        public const string Base = "/api/srm/catalogues/languages";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable ProgramArea catalogue.</summary>
    public static class ProgramAreas
    {
        public const string Base = "/api/srm/catalogues/program-areas";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable DocumentType catalogue.</summary>
    public static class DocumentTypes
    {
        public const string Base = "/api/srm/catalogues/document-types";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable PartnerType catalogue.</summary>
    public static class PartnerTypes
    {
        public const string Base = "/api/srm/catalogues/partner-types";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable CampaignType catalogue.</summary>
    public static class CampaignTypes
    {
        public const string Base = "/api/srm/catalogues/campaign-types";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable RedFlag catalogue.</summary>
    public static class RedFlags
    {
        public const string Base = "/api/srm/catalogues/red-flags";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable ProjectType catalogue.</summary>
    public static class ProjectTypes
    {
        public const string Base = "/api/srm/catalogues/project-types";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable Currency catalogue.</summary>
    public static class Currencies
    {
        public const string Base = "/api/srm/catalogues/currencies";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable TaskType catalogue.</summary>
    public static class TaskTypes
    {
        public const string Base = "/api/srm/catalogues/task-types";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>CRUD routes for the editable Tag catalogue.</summary>
    public static class Tags
    {
        public const string Base = "/api/srm/catalogues/tags";
        public const string Create = Base;
        public const string List = Base;
        public const string Get = $"{Base}/{{id}}";
        public const string Update = $"{Base}/{{id}}";
    }

    /// <summary>
    /// CRUD routes for the editable AssessmentCriterion catalogue — the per-partner-type evaluation criteria.
    /// <para>
    /// The asymmetry between <see cref="Create"/> and the rest is deliberate, not an oversight. Create is the
    /// only operation that has to be told which partner type the criterion belongs to, and addressing it under
    /// the parent makes a criterion without a partner type unrepresentable — there is no missing or mismatched
    /// id field in the body to validate — while leaving the bulk payload a bare top-level array like every
    /// other catalogue's. List, get and update are keyed by the criterion's own globally unique id; repeating
    /// the parent in those paths would only create the chance for path and record to disagree. There is no
    /// nested list route: <c>?partnerTypeId=</c> on <see cref="List"/> already returns it.
    /// </para>
    /// </summary>
    public static class AssessmentCriteria
    {
        public const string Base = "/api/srm/catalogues/assessment-criteria";
        public const string Create = $"{PartnerTypes.Base}/{{partnerTypeId:guid}}/assessment-criteria";
        public const string List = Base;
        public const string Get = $"{Base}/{{id:guid}}";
        public const string Update = $"{Base}/{{id:guid}}";
    }

    /// <summary>
    /// Routes for the City catalogue — the second parented catalogue, following AssessmentCriteria's route
    /// asymmetry (create nested under the parent, list/get/update flat on the city's own id) with two
    /// divergences of its own. <see cref="List"/> REQUIRES <c>?countryId=</c> — cities scale with their
    /// parents and an every-country page is never useful for browsing. And there is a second, nested read —
    /// <see cref="PickerList"/> — under the form permission rather than the catalogue-admin one: the
    /// dependent picker (select a country, choose among its cities) is filled by form users, who are not
    /// catalogue administrators. Cities also ride the aggregated directory as the opt-in <c>city</c> key,
    /// each item carrying its country as <c>parentId</c> — that serves the picker's whole dataset in the
    /// form's one catalogue fetch, while this route serves one country's slice on demand. The two nested
    /// GETs live on different paths because one verb+path cannot carry two policies.
    /// </summary>
    public static class Cities
    {
        public const string Base = "/api/srm/catalogues/cities";
        public const string Create = $"{Countries.Base}/{{countryId:guid}}/cities";
        public const string PickerList = $"{Countries.Base}/{{countryId:guid}}/cities";
        public const string List = Base;
        public const string Get = $"{Base}/{{id:guid}}";
        public const string Update = $"{Base}/{{id:guid}}";
    }
}
