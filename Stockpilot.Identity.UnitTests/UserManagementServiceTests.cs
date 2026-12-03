using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using Stockpilot.Application.Exceptions;
using Stockpilot.Identity.Models;
using Xunit;

namespace Stockpilot.Identity.UnitTests;

public class UserManagementServiceTests
{
    [Fact]
    public async Task CreateStaffUserAsync_WhenRequestIsValid_ShouldCreateStaffUserAndSendConfirmationEmail()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        var expectedUserId = Guid.NewGuid();
        fixture.UserManager.FindByNameAsync(request.UserName).Returns((ApplicationUser?)null);
        fixture.UserManager.FindByEmailAsync(request.Email).Returns((ApplicationUser?)null);
        fixture.UserManager.CreateAsync(Arg.Do<ApplicationUser>(user => user.Id = expectedUserId), request.Password)
            .Returns(IdentityResult.Success);
        fixture.UserManager.AddToRoleAsync(Arg.Any<ApplicationUser>(), "Staff").Returns(IdentityResult.Success);
        fixture.UserManager.GenerateEmailConfirmationTokenAsync(Arg.Any<ApplicationUser>()).Returns("confirmation token");

        var userId = await fixture.CreateService().CreateStaffUserAsync(request);

        userId.Should().Be(expectedUserId);
        await fixture.UserManager.Received(1).FindByNameAsync(request.UserName);
        await fixture.UserManager.Received(1).FindByEmailAsync(request.Email);
        await fixture.UserManager.Received(1).CreateAsync(
            Arg.Is<ApplicationUser>(user =>
                user.UserName == request.UserName &&
                user.Email == request.Email &&
                user.FullName == request.FullName &&
                user.IsActive),
            request.Password);
        await fixture.UserManager.Received(1).AddToRoleAsync(Arg.Any<ApplicationUser>(), "Staff");
        await fixture.UserManager.Received(1).GenerateEmailConfirmationTokenAsync(Arg.Any<ApplicationUser>());
        await fixture.EmailSender.Received(1).SendEmailAsync(
            request.Email,
            "Verify your StockPilot account",
            Arg.Is<string>(content => content.Contains("confirmation%20token")));
        await fixture.UserManager.DidNotReceive().DeleteAsync(Arg.Any<ApplicationUser>());
    }

    [Fact]
    public async Task CreateStaffUserAsync_WhenUsernameAlreadyExists_ShouldThrowConflictAndNotCreateUser()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        fixture.UserManager.FindByNameAsync(request.UserName).Returns(new ApplicationUser());

        var act = () => fixture.CreateService().CreateStaffUserAsync(request);

        var exception = await act.Should().ThrowAsync<ConflictExceptions>();
        exception.Which.Message.Should().Be("Username is already taken.");
        await fixture.UserManager.Received(1).FindByNameAsync(request.UserName);
        await fixture.UserManager.DidNotReceive().FindByEmailAsync(Arg.Any<string>());
        await fixture.UserManager.DidNotReceive().CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CreateStaffUserAsync_WhenEmailAlreadyExists_ShouldThrowConflictAndNotCreateUser()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        fixture.UserManager.FindByNameAsync(request.UserName).Returns((ApplicationUser?)null);
        fixture.UserManager.FindByEmailAsync(request.Email).Returns(new ApplicationUser());

        var act = () => fixture.CreateService().CreateStaffUserAsync(request);

        var exception = await act.Should().ThrowAsync<ConflictExceptions>();
        exception.Which.Message.Should().Be("Email address is already registered.");
        await fixture.UserManager.Received(1).FindByEmailAsync(request.Email);
        await fixture.UserManager.DidNotReceive().CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CreateStaffUserAsync_WhenPublicBaseUrlIsMissing_ShouldThrowInvalidOperationException()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        fixture.Configuration["Application:PublicBaseUrl"] = null;
        fixture.UserManager.FindByNameAsync(request.UserName).Returns((ApplicationUser?)null);
        fixture.UserManager.FindByEmailAsync(request.Email).Returns((ApplicationUser?)null);

        var act = () => fixture.CreateService().CreateStaffUserAsync(request);

        var exception = await act.Should().ThrowAsync<InvalidOperationException>();
        exception.Which.Message.Should().Be("Application:PublicBaseUrl is not configured.");
        await fixture.UserManager.DidNotReceive().CreateAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await fixture.UserManager.DidNotReceive().DeleteAsync(Arg.Any<ApplicationUser>());
    }

    [Fact]
    public async Task CreateStaffUserAsync_WhenIdentityUserCreationFails_ShouldThrowBadRequestAndNotAssignRole()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        fixture.UserManager.FindByNameAsync(request.UserName).Returns((ApplicationUser?)null);
        fixture.UserManager.FindByEmailAsync(request.Email).Returns((ApplicationUser?)null);
        fixture.UserManager.CreateAsync(Arg.Any<ApplicationUser>(), request.Password)
            .Returns(IdentityResult.Failed(new IdentityError { Description = "Password is invalid." }));

        var act = () => fixture.CreateService().CreateStaffUserAsync(request);

        var exception = await act.Should().ThrowAsync<BadRequestExceptions>();
        exception.Which.Message.Should().Be("Password is invalid.");
        await fixture.UserManager.Received(1).CreateAsync(Arg.Any<ApplicationUser>(), request.Password);
        await fixture.UserManager.DidNotReceive().AddToRoleAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
        await fixture.UserManager.DidNotReceive().DeleteAsync(Arg.Any<ApplicationUser>());
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CreateStaffUserAsync_WhenStaffRoleAssignmentFails_ShouldThrowBadRequestAndDeleteUser()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        fixture.UserManager.FindByNameAsync(request.UserName).Returns((ApplicationUser?)null);
        fixture.UserManager.FindByEmailAsync(request.Email).Returns((ApplicationUser?)null);
        fixture.UserManager.CreateAsync(Arg.Any<ApplicationUser>(), request.Password).Returns(IdentityResult.Success);
        fixture.UserManager.AddToRoleAsync(Arg.Any<ApplicationUser>(), "Staff")
            .Returns(IdentityResult.Failed(new IdentityError { Description = "Role assignment failed." }));

        var act = () => fixture.CreateService().CreateStaffUserAsync(request);

        var exception = await act.Should().ThrowAsync<BadRequestExceptions>();
        exception.Which.Message.Should().Be("Role assignment failed.");
        await fixture.UserManager.Received(1).AddToRoleAsync(Arg.Any<ApplicationUser>(), "Staff");
        await fixture.UserManager.Received(1).DeleteAsync(Arg.Any<ApplicationUser>());
        await fixture.UserManager.DidNotReceive().GenerateEmailConfirmationTokenAsync(Arg.Any<ApplicationUser>());
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CreateStaffUserAsync_WhenEmailSendingFails_ShouldDeleteUserAndRethrowFailure()
    {
        var fixture = new UserManagementServiceFixture();
        var request = UserManagementServiceFixture.CreateRequest();
        fixture.UserManager.FindByNameAsync(request.UserName).Returns((ApplicationUser?)null);
        fixture.UserManager.FindByEmailAsync(request.Email).Returns((ApplicationUser?)null);
        fixture.UserManager.CreateAsync(Arg.Any<ApplicationUser>(), request.Password).Returns(IdentityResult.Success);
        fixture.UserManager.AddToRoleAsync(Arg.Any<ApplicationUser>(), "Staff").Returns(IdentityResult.Success);
        fixture.UserManager.GenerateEmailConfirmationTokenAsync(Arg.Any<ApplicationUser>()).Returns("token");
        fixture.EmailSender.SendEmailAsync(request.Email, Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromException(new InvalidOperationException("Email service unavailable.")));

        var act = () => fixture.CreateService().CreateStaffUserAsync(request);

        var exception = await act.Should().ThrowAsync<InvalidOperationException>();
        exception.Which.Message.Should().Be("Email service unavailable.");
        await fixture.EmailSender.Received(1).SendEmailAsync(request.Email, Arg.Any<string>(), Arg.Any<string>());
        await fixture.UserManager.Received(1).DeleteAsync(Arg.Any<ApplicationUser>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_WhenTokenIsValid_ShouldConfirmEmail()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        var user = new ApplicationUser { Id = userId, EmailConfirmed = false };
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns(user);
        fixture.UserManager.ConfirmEmailAsync(user, "valid-token").Returns(IdentityResult.Success);

        await fixture.CreateService().ConfirmEmailAsync(userId, "valid-token");

        await fixture.UserManager.Received(1).FindByIdAsync(userId.ToString());
        await fixture.UserManager.Received(1).ConfirmEmailAsync(user, "valid-token");
    }

    [Fact]
    public async Task ConfirmEmailAsync_WhenUserDoesNotExist_ShouldThrowNotFound()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns((ApplicationUser?)null);

        var act = () => fixture.CreateService().ConfirmEmailAsync(userId, "token");

        var exception = await act.Should().ThrowAsync<NotFoundExceptions>();
        exception.Which.Message.Should().Be("User not found. doesn't exist");
        await fixture.UserManager.Received(1).FindByIdAsync(userId.ToString());
        await fixture.UserManager.DidNotReceive().ConfirmEmailAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_WhenEmailIsAlreadyConfirmed_ShouldThrowConflict()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        var user = new ApplicationUser { Id = userId, EmailConfirmed = true };
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns(user);

        var act = () => fixture.CreateService().ConfirmEmailAsync(userId, "token");

        var exception = await act.Should().ThrowAsync<ConflictExceptions>();
        exception.Which.Message.Should().Be("Email address is already confirmed.");
        await fixture.UserManager.DidNotReceive().ConfirmEmailAsync(Arg.Any<ApplicationUser>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_WhenConfirmationTokenIsInvalid_ShouldThrowBadRequest()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        var user = new ApplicationUser { Id = userId, EmailConfirmed = false };
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns(user);
        fixture.UserManager.ConfirmEmailAsync(user, "invalid-token")
            .Returns(IdentityResult.Failed(new IdentityError { Description = "Invalid token." }));

        var act = () => fixture.CreateService().ConfirmEmailAsync(userId, "invalid-token");

        var exception = await act.Should().ThrowAsync<BadRequestExceptions>();
        exception.Which.Message.Should().Be("Invalid token.");
        await fixture.UserManager.Received(1).ConfirmEmailAsync(user, "invalid-token");
    }

    [Fact]
    public async Task ResendConfirmationEmailAsync_WhenUserDoesNotExist_ShouldThrowNotFound()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns((ApplicationUser?)null);

        var act = () => fixture.CreateService().ResendConfirmationEmailAsync(userId);

        var exception = await act.Should().ThrowAsync<NotFoundExceptions>();
        exception.Which.Message.Should().Be("User not found. doesn't exist");
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ResendConfirmationEmailAsync_WhenEmailIsAlreadyConfirmed_ShouldThrowConflict()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        var user = new ApplicationUser { Id = userId, EmailConfirmed = true };
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns(user);

        var act = () => fixture.CreateService().ResendConfirmationEmailAsync(userId);

        var exception = await act.Should().ThrowAsync<ConflictExceptions>();
        exception.Which.Message.Should().Be("Email address is already confirmed.");
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ResendConfirmationEmailAsync_WhenPublicBaseUrlIsMissing_ShouldThrowInvalidOperationException()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        var user = new ApplicationUser { Id = userId, EmailConfirmed = false };
        fixture.Configuration["Application:PublicBaseUrl"] = string.Empty;
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns(user);

        var act = () => fixture.CreateService().ResendConfirmationEmailAsync(userId);

        var exception = await act.Should().ThrowAsync<InvalidOperationException>();
        exception.Which.Message.Should().Be("Application:PublicBaseUrl is not configured.");
        await fixture.EmailSender.DidNotReceive().SendEmailAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ResendConfirmationEmailAsync_WhenUserIsUnconfirmed_ShouldGenerateTokenAndSendConfirmationEmail()
    {
        var fixture = new UserManagementServiceFixture();
        var userId = Guid.NewGuid();
        const string token = "token+with/slash?and&value";
        var user = new ApplicationUser
        {
            Id = userId,
            Email = "staff.user@example.com",
            FullName = "Staff User <Admin>",
            EmailConfirmed = false
        };
        fixture.UserManager.FindByIdAsync(userId.ToString()).Returns(user);
        fixture.UserManager.GenerateEmailConfirmationTokenAsync(user).Returns(token);

        await fixture.CreateService().ResendConfirmationEmailAsync(userId);

        await fixture.UserManager.Received(1).GenerateEmailConfirmationTokenAsync(user);
        await fixture.EmailSender.Received(1).SendEmailAsync(
            user.Email,
            "Verify your StockPilot account",
            Arg.Is<string>(content =>
                content.Contains(userId.ToString()) &&
                content.Contains(Uri.EscapeDataString(token)) &&
                content.Contains("https://stockpilot.test/api/users/confirm-email") &&
                content.Contains("Hello Staff User &lt;Admin&gt;")));
    }
}
