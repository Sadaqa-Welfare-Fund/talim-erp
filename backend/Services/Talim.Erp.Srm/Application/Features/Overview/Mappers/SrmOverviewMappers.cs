using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;

namespace Talim.Erp.Srm.Application.Features.Overview.Mappers;

/// <summary>
/// Maps the composite DTO to the wire response by delegating to each module's own mapper. It adds no shape of its
/// own: a module's member is whatever that module publishes for itself, which is what keeps the composite from
/// ever drifting from the endpoints it composes.
/// <para>
/// A null member stays null and is dropped from the payload by the response's serialization attributes, so a
/// module that was not requested and a module the caller may not read look the same on the wire — absent, rather
/// than present and empty.
/// </para>
/// </summary>
internal static class SrmOverviewMappers
{
    public static SrmOverviewResponse ToResponse(SrmOverviewDto d) => new(
        d.GeneratedAt,
        d.Campaigns is null ? null : CampaignMappers.ToStatisticsResponse(d.Campaigns),
        d.Partners is null ? null : PartnerMappers.ToStatisticsResponse(d.Partners),
        d.Contacts is null ? null : ContactMappers.ToStatisticsResponse(d.Contacts),
        d.Projects is null ? null : ProjectMappers.ToStatisticsResponse(d.Projects),
        d.Tasks is null ? null : TaskMappers.ToStatisticsResponse(d.Tasks),
        d.Notes is null ? null : NoteMappers.ToStatisticsResponse(d.Notes),
        d.Documents is null ? null : DocumentMappers.ToStatisticsResponse(d.Documents));
}
