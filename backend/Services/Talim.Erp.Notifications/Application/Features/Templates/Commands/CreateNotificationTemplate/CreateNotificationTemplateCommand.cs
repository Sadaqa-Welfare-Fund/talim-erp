using Ardalis.Result;
using Talim.Erp.SharedKernel.Behaviors;
using Mediator;

namespace Talim.Erp.Notifications.Application.Features.Templates.Commands.CreateNotificationTemplate;

public sealed record CreateNotificationTemplateCommand(
    string Key,
    string SubjectTemplate,
    string BodyTemplate,
    bool IsHtml) : IRequest<Result<Guid>>, ITransactional;


