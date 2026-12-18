// Project-wide globals for the Identity module.
//
// Convention: Domain and Application files MUST NOT reference any
// Talim.Erp.Identity.Infrastructure.* type. The Infrastructure
// namespaces are listed below for the convenience of Infrastructure and Api files,
// but Clean Architecture rules apply at the layer level — code review and the
// directory structure (Domain/, Application/, Infrastructure/, Api/) enforce the
// boundary, not the compiler. If you find an Infrastructure type leaking into
// Domain/Application, that's a bug in the dependent file, not in this list.

// Shared across all layers (Domain, Application, Infrastructure, Api)
global using System.Net.Http.Headers;
global using Ardalis.GuardClauses;
global using FluentValidation;
global using Mediator;
global using Microsoft.AspNetCore.Builder;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Hosting;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;

// Application layer contracts (safe for all layers to reference)
global using Talim.Erp.Identity.Abstractions.Authorization;
global using Talim.Erp.Identity.Application.Contracts.External;
global using Talim.Erp.Identity.Application.Contracts.Persistence;

// Infrastructure-only — used by Infrastructure and Api layers, not Domain/Application.
// See convention comment at the top of this file.
global using Aspire.Npgsql.EntityFrameworkCore.PostgreSQL;
global using Talim.Erp.Identity.Infrastructure.Authorization;
global using Talim.Erp.Identity.Infrastructure.Options;
global using Talim.Erp.Identity.Infrastructure.Persistence;
global using Talim.Erp.Identity.Infrastructure.Repositories;
global using Talim.Erp.Identity.Infrastructure.Services;

// Type aliases
global using AppAssemblyReference = Talim.Erp.Identity.Application.AssemblyReference;
