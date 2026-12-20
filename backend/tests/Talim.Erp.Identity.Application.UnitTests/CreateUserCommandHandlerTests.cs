using System.Net;
using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Exceptions;
using Ardalis.Result;
using Microsoft.Extensions.Logging.Abstractions;

namespace Talim.Erp.Identity.Application.UnitTests;

public sealed class CreateUserCommandHandlerTests
{
    private const string Sub = "3f2b9c10-0000-4000-8000-abcdefabcdef";

    private static (CreateUserCommandHandler handler, Mock<IExternalDirectoryClient> directory, Mock<IUserRepository> users) Build(
        string? createdSub = Sub)
    {
        var directory = new Mock<IExternalDirectoryClient>();
        directory.Setup(d => d.CreateUserAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdSub!);
        directory.Setup(d => d.CreateUserWithTempPasswordAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdSub!);

        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByExternalIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        users.Setup(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken _) => u);

        var handler = new CreateUserCommandHandler(
            directory.Object, users.Object, TimeProvider.System, NullLogger<CreateUserCommandHandler>.Instance);

        return (handler, directory, users);
    }

    [Fact]
    public async Task Creates_in_directory_and_stages_the_mirror_row()
    {
        var (handler, directory, users) = Build();

        var result = await handler.Handle(
            new CreateUserCommand("ana@org.au", "Ana Souza", null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);

        // The email doubles as the Keycloak username, and the display name is split for the payload.
        directory.Verify(d => d.CreateUserAsync(
            "ana@org.au", "Ana", "Souza", "ana@org.au", It.IsAny<CancellationToken>()), Times.Once);

        users.Verify(r => r.AddAsync(
            It.Is<User>(u =>
                u.ExternalId.Value == Sub &&
                u.Username == "ana@org.au" &&
                u.Email == "ana@org.au" &&
                u.FirstName == "Ana" &&
                u.LastName == "Souza" &&
                u.IsActive),
            It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal(Sub, result.Value.ExternalId);
    }

    [Theory]
    // Everything after the first space is the last name — sadaqa's rule, kept verbatim.
    [InlineData("Ana Souza", "Ana", "Souza")]
    [InlineData("Ana Paula Souza", "Ana", "Paula Souza")]
    [InlineData("Ana", "Ana", "")]
    [InlineData("  Ana Souza  ", "Ana", "Souza")]
    public async Task Splits_the_display_name_on_the_first_space(string displayName, string firstName, string lastName)
    {
        var (handler, directory, _) = Build();

        await handler.Handle(new CreateUserCommand("ana@org.au", displayName, null), CancellationToken.None);

        directory.Verify(d => d.CreateUserAsync(
            "ana@org.au", firstName, lastName, "ana@org.au", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_blank_display_name_does_not_throw()
    {
        var (handler, _, users) = Build();

        var result = await handler.Handle(new CreateUserCommand("ana@org.au", "   ", null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        users.Verify(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Null_temporary_password_creates_without_a_credential()
    {
        var (handler, directory, _) = Build();

        await handler.Handle(new CreateUserCommand("ana@org.au", "Ana Souza", null), CancellationToken.None);

        directory.Verify(d => d.CreateUserAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        directory.Verify(d => d.CreateUserWithTempPasswordAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task A_temporary_password_selects_the_credentialled_directory_call()
    {
        var (handler, directory, _) = Build();

        await handler.Handle(new CreateUserCommand("ana@org.au", "Ana Souza", "Passw0rd!"), CancellationToken.None);

        directory.Verify(d => d.CreateUserWithTempPasswordAsync(
            "ana@org.au", "Ana", "Souza", "ana@org.au", "Passw0rd!", It.IsAny<CancellationToken>()), Times.Once);
        directory.Verify(d => d.CreateUserAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Keycloak_conflict_maps_to_Conflict_without_leaking_the_provider_body()
    {
        const string providerBody = "{\"errorMessage\":\"User exists with same email\"}";

        var (handler, directory, users) = Build();
        directory.Setup(d => d.CreateUserAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeycloakAdminException(HttpStatusCode.Conflict, providerBody));

        var result = await handler.Handle(
            new CreateUserCommand("ana@org.au", "Ana Souza", null), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.DoesNotContain(result.Errors, e => e.Contains("errorMessage", StringComparison.Ordinal));
        users.Verify(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Other_Keycloak_failures_map_to_Error_and_stage_nothing()
    {
        var (handler, directory, users) = Build();
        directory.Setup(d => d.CreateUserAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeycloakAdminException(HttpStatusCode.Forbidden, "no manage-users role"));

        var result = await handler.Handle(
            new CreateUserCommand("ana@org.au", "Ana Souza", null), CancellationToken.None);

        Assert.Equal(ResultStatus.Error, result.Status);
        Assert.DoesNotContain(result.Errors, e => e.Contains("manage-users", StringComparison.Ordinal));
        users.Verify(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_already_mirrored_subject_is_returned_without_a_second_row()
    {
        var existing = User.Create(
            ExternalUserId.From(Sub), "ana@org.au", "ana@org.au", "Ana", "Souza", DateTimeOffset.UtcNow);

        var (handler, _, users) = Build();
        users.Setup(r => r.GetByExternalIdAsync(Sub, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await handler.Handle(
            new CreateUserCommand("ana@org.au", "Ana Souza", null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(existing.Id, result.Value.Id);
        users.Verify(r => r.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task A_created_user_holds_no_roles()
    {
        var (handler, _, _) = Build();

        var result = await handler.Handle(
            new CreateUserCommand("ana@org.au", "Ana Souza", null), CancellationToken.None);

        Assert.Empty(result.Value.Roles);
    }
}
