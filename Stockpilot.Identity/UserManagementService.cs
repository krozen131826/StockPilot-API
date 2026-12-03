using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Stockpilot.Application.Exceptions;
using Stockpilot.Identity.Contracts;
using Stockpilot.Identity.Models;

namespace Stockpilot.Identity.Services;

public class UserManagementService : IUserManagementService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;

    public UserManagementService(
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _emailSender = emailSender;
        _configuration = configuration;
    }


    public async Task<Guid> CreateStaffUserAsync(
        CreateStaffUserRequestModel request)
    {
        var existingUserName = await _userManager.FindByNameAsync(
            request.UserName);

        if (existingUserName is not null)
        {
            throw new ConflictExceptions("Username is already taken.");
        }

        var existingEmail = await _userManager.FindByEmailAsync(
            request.Email);

        if (existingEmail is not null)
        {
            throw new ConflictExceptions("Email address is already registered.");
        }

        var publicBaseUrl = _configuration["Application:PublicBaseUrl"];

        if (string.IsNullOrWhiteSpace(publicBaseUrl))
        {
            throw new InvalidOperationException(
                "Application:PublicBaseUrl is not configured.");
        }

        var user = new ApplicationUser
        {
            UserName = request.UserName,
            Email = request.Email,
            FullName = request.FullName,
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(
            user,
            request.Password);

        if (!createResult.Succeeded)
        {
            var errors = string.Join(
                "; ",
                createResult.Errors.Select(error => error.Description));

            throw new BadRequestExceptions(errors);
        }

        try
        {
            var roleResult = await _userManager.AddToRoleAsync(user, "Staff");

            if (!roleResult.Succeeded)
            {
                var errors = string.Join(
                    "; ",
                    roleResult.Errors.Select(error => error.Description));

                throw new BadRequestExceptions(errors);
            }

            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            await SendConfirmationEmailAsync(user, token, publicBaseUrl);

            return user.Id;
        }
        catch
        {
            await _userManager.DeleteAsync(user);
            throw;
        }
    }

    public async Task ConfirmEmailAsync(Guid userId, string token)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
        {
            throw new NotFoundExceptions("User not found.");
        }

        if (user.EmailConfirmed)
        {
            throw new ConflictExceptions("Email address is already confirmed.");
        }

        var result = await _userManager.ConfirmEmailAsync(user, token);

        if (!result.Succeeded)
        {
            var errors = string.Join(
                "; ",
                result.Errors.Select(error => error.Description));

            throw new BadRequestExceptions(errors);
        }
    }

    public async Task ResendConfirmationEmailAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null)
        {
            throw new NotFoundExceptions("User not found.");
        }

        if (user.EmailConfirmed)
        {
            throw new ConflictExceptions("Email address is already confirmed.");
        }

        var publicBaseUrl = _configuration["Application:PublicBaseUrl"];

        if (string.IsNullOrWhiteSpace(publicBaseUrl))
        {
            throw new InvalidOperationException(
                "Application:PublicBaseUrl is not configured.");
        }

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await SendConfirmationEmailAsync(user, token, publicBaseUrl);
    }

    private async Task SendConfirmationEmailAsync(
        ApplicationUser user,
        string token,
        string publicBaseUrl)
    {
        var confirmationUrl = $"{publicBaseUrl.TrimEnd('/')}/api/users/confirm-email" +
                              $"?userId={user.Id}" +
                              $"&token={Uri.EscapeDataString(token)}";

        var encodedConfirmationUrl =
            System.Text.Encodings.Web.HtmlEncoder.Default.Encode(confirmationUrl);

        var emailContent = $"""
        <h2>Welcome to StockPilot!</h2>
        <p>Hello {System.Net.WebUtility.HtmlEncode(user.FullName)},</p>
        <p>Please verify your StockPilot account email address.</p>
        <p>Please click the link below to verify your email address:</p>
        <p>
            <a href="{encodedConfirmationUrl}">Verify Email Address</a>
        </p>
        <p>If you did not expect this email, you can ignore it.</p>
        """;

        await _emailSender.SendEmailAsync(
            user.Email!,
            "Verify your StockPilot account",
            emailContent);
    }

}