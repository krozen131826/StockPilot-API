using Stockpilot.Identity.Models;

namespace Stockpilot.Identity.Contracts;

public interface IUserManagementService
{
    Task<Guid> CreateStaffUserAsync(CreateStaffUserRequestModel request);
    Task ConfirmEmailAsync(Guid userId, string token);
    Task ResendConfirmationEmailAsync(Guid userId);
}
