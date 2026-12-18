using System.Net;
using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.Identity.Application.Mappers;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Exceptions;
using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;

public sealed class CreateUserCommandHandler(
    IExternalDirectoryClient directoryClient,
    IUserRepository userRepository,
    TimeProvider timeProvider,
    ILogger<CreateUserCommandHandler> logger)
    : IRequestHandler<CreateUserCommand, Result<UserDto>>
{
    private readonly IExternalDirectoryClient _directoryClient = directoryClient;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<CreateUserCommandHandler> _logger = logger;

    public async ValueTask<Result<UserDto>> Handle(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();
        var displayName = command.DisplayName.Trim();
        var (firstName, lastName) = SplitDisplayName(displayName);

        // Keycloak first, and outside the transaction. Two reasons, both binding: the subject it returns IS the
        // mirror's key, so the local row cannot be written before it; and an external HTTP call must not be held
        // open across the TransactionBehavior boundary. TransactionBehavior opens the transaction only after this
        // handler returns, so nothing is staged while this call is in flight.
        string externalId;
        try
        {
            externalId = command.TemporaryPassword is null
                ? await _directoryClient.CreateUserAsync(email, firstName, lastName, username: email, cancellationToken)
                : await _directoryClient.CreateUserWithTempPasswordAsync(
                    email, firstName, lastName, username: email, command.TemporaryPassword, cancellationToken);
        }
        catch (KeycloakAdminException ex)
        {
            // The provider's body goes to the log, never to the caller: ErrorHandlingMiddleware redacts exception
            // detail outside Development because upstream messages can carry secrets, and a Result message would
            // bypass that redaction entirely.
            _logger.LogWarning(
                ex,
                "Keycloak rejected user creation for {Email} with {Status}. Body: {Body}",
                email, ex.Status, ex.Body);

            return ex.Status == HttpStatusCode.Conflict
                ? Result<UserDto>.Conflict("A user with this email already exists.")
                : Result<UserDto>.Error("The identity provider rejected the user creation request.");
        }

        // Idempotency, as in talim: a subject already mirrored (typically imported by KeycloakUserSyncJob) is
        // returned unchanged rather than duplicated.
        var existing = await _userRepository.GetByExternalIdAsync(externalId, cancellationToken);
        if (existing is not null)
        {
            return Result<UserDto>.Success(UserMapper.ToDto(existing));
        }

        // Carries the same first/last split as the directory payload — the factory already existed for the sync
        // path and encodes exactly this rule.
        var user = User.CreateFromExternalSync(
            ExternalUserId.From(externalId), email, displayName, _timeProvider.GetUtcNow());

        await _userRepository.AddAsync(user, cancellationToken);

        // No compensating DeleteUserAsync if the transaction below fails. KeycloakUserSyncJob upserts by
        // ExternalId, so the orphaned Keycloak user is adopted within one cron cycle, converging on the same state
        // a failed role assignment would leave: a mirrored user holding no role.
        return Result<UserDto>.Success(UserMapper.ToDto(user));
    }

    /// <summary>
    /// sadaqa's rule, kept verbatim: everything after the first space is the last name, so "Ana Paula Souza"
    /// becomes ("Ana", "Paula Souza"). <see cref="User.CreateFromExternalSync"/> applies the same split to the
    /// mirror row; this one feeds the Keycloak payload.
    /// </summary>
    private static (string FirstName, string LastName) SplitDisplayName(string displayName)
    {
        var parts = displayName.Split(' ', 2);
        return (parts.Length > 0 ? parts[0] : string.Empty, parts.Length > 1 ? parts[1] : string.Empty);
    }
}
