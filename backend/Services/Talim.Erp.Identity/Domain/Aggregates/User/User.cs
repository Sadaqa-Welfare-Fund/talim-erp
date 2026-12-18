using Ardalis.GuardClauses;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Identity.Domain.Aggregates.User;

/// <summary>
/// Represents a locally synced user from the external identity provider (Keycloak).
/// Enables relational references to users from other modules.
/// <para>
/// Soft-deletable: a deleted member's Keycloak account is gone, so the row stays only to keep history and other
/// modules' references resolving. Deletion is final — no restore, no activation, and a sync never revives it.
/// </para>
/// </summary>
public sealed class User : SoftDeletableEntity, IAggregateRoot
{
    private User()
    {
        Username = string.Empty;
    }

    private User(ExternalUserId externalId, string username, string? email, string? firstName, string? lastName, DateTimeOffset nowUtc)
    {
        Id = Guid.NewGuid();
        ExternalId = externalId;
        Username = username;
        Email = email;
        FirstName = firstName;
        LastName = lastName;
        IsActive = true;
        LastSyncedUtc = nowUtc;
    }

    public ExternalUserId ExternalId { get; private set; } = ExternalUserId.From(Guid.Empty.ToString());

    public string Username { get; private set; }

    public string? Email { get; private set; }

    public string? FirstName { get; private set; }

    public string? LastName { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset LastSyncedUtc { get; private set; }

    public string DisplayName =>
        !string.IsNullOrWhiteSpace(FirstName) || !string.IsNullOrWhiteSpace(LastName)
            ? $"{FirstName} {LastName}".Trim()
            : Username;

    public static User Create(ExternalUserId externalId, string username, string? email, string? firstName, string? lastName, DateTimeOffset nowUtc)
    {
        Guard.Against.Null(externalId);
        Guard.Against.NullOrWhiteSpace(username);

        return new User(externalId, username.Trim(), email?.Trim(), firstName?.Trim(), lastName?.Trim(), nowUtc);
    }

    public static User CreateFromExternalSync(ExternalUserId externalId, string email, string displayName, DateTimeOffset nowUtc)
    {
        Guard.Against.Null(externalId);
        Guard.Against.NullOrWhiteSpace(email);

        var trimmedEmail = email.Trim();
        var trimmedDisplay = displayName?.Trim() ?? string.Empty;
        var nameParts = trimmedDisplay.Split(' ', 2);
        var firstName = nameParts.Length > 0 ? nameParts[0] : null;
        var lastName = nameParts.Length > 1 ? nameParts[1] : null;

        return new User(externalId, trimmedEmail, trimmedEmail, firstName, lastName, nowUtc);
    }

    public void UpdateName(string? firstName, string? lastName)
    {
        FirstName = firstName?.Trim();
        LastName = lastName?.Trim();
    }

    public void UpdateFromSync(string username, string? email, string? firstName, string? lastName, bool isActive, DateTimeOffset nowUtc)
    {
        Guard.Against.NullOrWhiteSpace(username);

        Username = username.Trim();
        Email = email?.Trim();
        FirstName = firstName?.Trim();
        LastName = lastName?.Trim();
        IsActive = isActive && !IsDeleted;
        LastSyncedUtc = nowUtc;
    }

    public void Deactivate() => IsActive = false;

    public void Activate()
    {
        if (IsDeleted)
        {
            throw new InvalidOperationException("A deleted user can't be activated.");
        }

        IsActive = true;
    }

    /// <summary>Soft-deletes the user (idempotent: a second call keeps the first deletion) and deactivates them.</summary>
    public void Delete(Guid? actorUserId, DateTimeOffset nowUtc)
    {
        if (IsDeleted)
        {
            return;
        }

        MarkDeleted(actorUserId?.ToString(), nowUtc);
        IsActive = false;
    }

    /// <summary>Deletion is final: the Keycloak account no longer exists, so the local row can't come back.</summary>
    public override void Restore() =>
        throw new InvalidOperationException("A deleted user can't be restored.");
}
