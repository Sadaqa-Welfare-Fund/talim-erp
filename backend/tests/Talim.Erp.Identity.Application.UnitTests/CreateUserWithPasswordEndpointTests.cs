using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Api.Endpoints.Users;
using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;
using Talim.Erp.Identity.Infrastructure.Options;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Identity.Application.UnitTests;

public sealed class CreateUserWithPasswordEndpointTests
{
    private static readonly UserDto Created = new(
        Guid.NewGuid(), "kc-sub", "ana@org.au", "ana@org.au", "Ana", "Souza", "Ana Souza",
        IsActive: true, LastSyncedUtc: DateTimeOffset.UtcNow, Roles: []);

    private static CreateUserWithPasswordRequest Request() => new()
    {
        Email = "ana@org.au",
        DisplayName = "Ana Souza",
        TemporaryPassword = "Passw0rd!"
    };

    private static (CreateUserWithPasswordEndpoint endpoint, Mock<IMediator> mediator) Build(bool allowTemporaryPassword)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<UserDto>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<UserDto>.Success(Created));

        var options = Options.Create(new IdentityProvisioningOptions
        {
            AllowTemporaryPassword = allowTemporaryPassword
        });

        var endpoint = Factory.Create<CreateUserWithPasswordEndpoint>(_ => { }, mediator.Object, options);
        return (endpoint, mediator);
    }

    [Fact]
    public async Task Disabled_answers_404_and_never_reaches_the_directory()
    {
        var (endpoint, mediator) = Build(allowTemporaryPassword: false);

        var result = await endpoint.ExecuteAsync(Request(), CancellationToken.None);

        Assert.IsType<NotFound>(result.Result);
        mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<UserDto>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Enabled_provisions_with_the_temporary_password()
    {
        var (endpoint, mediator) = Build(allowTemporaryPassword: true);

        var result = await endpoint.ExecuteAsync(Request(), CancellationToken.None);

        var created = Assert.IsType<Created<UserResponse>>(result.Result);
        Assert.Equal($"/api/identity/users/{Created.ExternalId}", created.Location);
        Assert.Empty(created.Value!.Roles);

        mediator.Verify(m => m.Send(
            It.Is<IRequest<Result<UserDto>>>(r => ((CreateUserCommand)r).TemporaryPassword == "Passw0rd!"),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
