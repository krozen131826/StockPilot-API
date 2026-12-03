using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Stockpilot.Identity.Contracts;
using Stockpilot.Identity.Models;
using Xunit;

namespace Stockpilot.Api.IntegrationTests;

public class UserManagementControllerTests
{
    [Fact]
    public async Task CreateStaff_WhenAdministratorIsAuthenticated_ShouldInvokeUserManagementService()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateAuthenticatedClient(factory, userManagementService, "Administrator");
        var request = new CreateStaffUserRequestModel
        {
            UserName = "staff.user",
            Email = "staff.user@example.com",
            Password = "Password123!",
            FullName = "Staff User"
        };

        var response = await client.PostAsJsonAsync(
            "/api/users/create-staff",
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        responseBody.GetProperty("userId").GetGuid().Should().Be(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        userManagementService.CreateStaffUserRequest.Should().BeEquivalentTo(request);
    }

    [Fact]
    public async Task CreateStaff_WhenStaffIsAuthenticated_ShouldReturnForbidden()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateAuthenticatedClient(factory, userManagementService, "Staff");

        var response = await client.PostAsJsonAsync(
            "/api/users/create-staff",
            new CreateStaffUserRequestModel(),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        userManagementService.CreateStaffUserRequest.Should().BeNull();
    }

    [Fact]
    public async Task CreateStaff_WhenUnauthenticated_ShouldReturnUnauthorized()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateClient(factory, userManagementService);

        var response = await client.PostAsJsonAsync(
            "/api/users/create-staff",
            new CreateStaffUserRequestModel(),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        userManagementService.CreateStaffUserRequest.Should().BeNull();
    }

    [Fact]
    public async Task ResendConfirmation_WhenAdministratorIsAuthenticated_ShouldInvokeUserManagementService()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateAuthenticatedClient(factory, userManagementService, "Administrator");
        var userId = Guid.NewGuid();

        var response = await client.PostAsync(
            $"/api/users/resend-confirmation/{userId}",
            null,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        responseBody.GetProperty("message").GetString().Should().Be("Verification email has been resent.");
        userManagementService.ResentUserId.Should().Be(userId);
        userManagementService.ResendConfirmationEmailCallCount.Should().Be(1);
    }

    [Fact]
    public async Task ResendConfirmation_WhenStaffIsAuthenticated_ShouldReturnForbidden()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateAuthenticatedClient(factory, userManagementService, "Staff");

        var response = await client.PostAsync(
            $"/api/users/resend-confirmation/{Guid.NewGuid()}",
            null,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        userManagementService.ResentUserId.Should().BeNull();
        userManagementService.ResendConfirmationEmailCallCount.Should().Be(0);
    }

    [Fact]
    public async Task ResendConfirmation_WhenUnauthenticated_ShouldReturnUnauthorized()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateClient(factory, userManagementService);

        var response = await client.PostAsync(
            $"/api/users/resend-confirmation/{Guid.NewGuid()}",
            null,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        userManagementService.ResentUserId.Should().BeNull();
        userManagementService.ResendConfirmationEmailCallCount.Should().Be(0);
    }

    [Fact]
    public async Task ConfirmEmail_WhenUnauthenticatedWithValidParameters_ShouldInvokeUserManagementService()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateClient(factory, userManagementService);
        var userId = Guid.NewGuid();
        const string token = "confirmation-token";

        var response = await client.GetAsync(
            $"/api/users/confirm-email?userId={userId}&token={Uri.EscapeDataString(token)}",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var responseBody = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        responseBody.GetProperty("message").GetString().Should().Be("Email address successfully verified. You can now log in.");
        userManagementService.ConfirmedUserId.Should().Be(userId);
        userManagementService.ConfirmedToken.Should().Be(token);
    }

    [Fact]
    public async Task ConfirmEmail_WhenAuthenticatedWithValidParameters_ShouldAllowAnonymousRequest()
    {
        using var factory = new CustomWebApplicationFactory();
        var userManagementService = new RecordingUserManagementService();
        using var client = CreateAuthenticatedClient(factory, userManagementService, "Staff");
        var userId = Guid.NewGuid();
        const string token = "another-token";

        var response = await client.GetAsync(
            $"/api/users/confirm-email?userId={userId}&token={Uri.EscapeDataString(token)}",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        userManagementService.ConfirmedUserId.Should().Be(userId);
        userManagementService.ConfirmedToken.Should().Be(token);
    }

    private static HttpClient CreateClient(
        CustomWebApplicationFactory factory,
        RecordingUserManagementService userManagementService)
    {
        return factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IUserManagementService>();
                services.AddSingleton<IUserManagementService>(userManagementService);
            });
        }).CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    private static HttpClient CreateAuthenticatedClient(
        CustomWebApplicationFactory factory,
        RecordingUserManagementService userManagementService,
        string role)
    {
        var client = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IUserManagementService>();
                services.AddSingleton<IUserManagementService>(userManagementService);
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "Test";
                    options.DefaultChallengeScheme = "Test";
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
            });
        }).CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        return client;
    }

    private sealed class RecordingUserManagementService : IUserManagementService
    {
        public CreateStaffUserRequestModel? CreateStaffUserRequest { get; private set; }
        public Guid? ConfirmedUserId { get; private set; }
        public string? ConfirmedToken { get; private set; }
        public Guid? ResentUserId { get; private set; }
        public int ResendConfirmationEmailCallCount { get; private set; }

        public Task<Guid> CreateStaffUserAsync(CreateStaffUserRequestModel request)
        {
            CreateStaffUserRequest = request;
            return Task.FromResult(Guid.Parse("11111111-1111-1111-1111-111111111111"));
        }

        public Task ConfirmEmailAsync(Guid userId, string token)
        {
            ConfirmedUserId = userId;
            ConfirmedToken = token;
            return Task.CompletedTask;
        }

        public Task ResendConfirmationEmailAsync(Guid userId)
        {
            ResentUserId = userId;
            ResendConfirmationEmailCallCount++;
            return Task.CompletedTask;
        }
    }
}
