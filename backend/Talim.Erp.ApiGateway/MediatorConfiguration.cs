using Mediator;
using Microsoft.Extensions.DependencyInjection;

// The gateway hosts the single aggregated Mediator: its source generator discovers handlers from every
// referenced module assembly (Notifications/Identity/Partner). Namespace scopes the generated types to the
// gateway to avoid clashing with the Mediator abstractions; Scoped lifetime matches the per-request
// DbContext the handlers depend on. Mirrors the sadaqa_erp gateway.
[assembly: MediatorOptions(Namespace = "Talim.Erp.ApiGateway", ServiceLifetime = ServiceLifetime.Scoped)]
