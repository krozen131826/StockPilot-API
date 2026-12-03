using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockpilot.Identity.Contracts;
using Stockpilot.Identity.Models;

namespace Stockpilot.Api.Controllers;

[Route("api/users")]
[ApiController]
public class UserManagementController : ControllerBase
{
    private readonly IUserManagementService _userManagementService;

    public UserManagementController(
        IUserManagementService userManagementService)
    {
        _userManagementService = userManagementService;
    }


    [HttpPost("create-staff")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> CreateStaff(
    [FromBody] CreateStaffUserRequestModel request)
    {
        var userId = await _userManagementService.CreateStaffUserAsync(request);

        return Ok(new
        {
            Message = "Staff account created. Verification email has been sent.",
            UserId = userId
        });
    }

    [HttpPost("resend-confirmation/{userId}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> ResendConfirmation(Guid userId)
    {
        await _userManagementService.ResendConfirmationEmailAsync(userId);

        return Ok(new
        {
            Message = "Verification email has been resent."
        });
    }

    [HttpGet("confirm-email")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(
    [FromQuery] Guid userId,
    [FromQuery] string token)
    {
        await _userManagementService.ConfirmEmailAsync(userId, token);

        return Ok(new
        {
            Message = "Email address successfully verified. You can now log in."
        });
    }
}