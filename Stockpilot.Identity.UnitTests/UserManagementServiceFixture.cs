using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Stockpilot.Identity.Contracts;
using Stockpilot.Identity.Models;
using Stockpilot.Identity.Services;

namespace Stockpilot.Identity.UnitTests;

public sealed class UserManagementServiceFixture
{
    public UserManager<ApplicationUser> UserManager { get; }
    public IEmailSender EmailSender { get; }
    public IConfiguration Configuration { get; }

    public UserManagementServiceFixture()
    {
        var userStore = Substitute.For<IUserStore<ApplicationUser>>();
        UserManager = Substitute.For<UserManager<ApplicationUser>>(
            userStore,
            Options.Create(new IdentityOptions()),
            Substitute.For<IPasswordHasher<ApplicationUser>>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            Substitute.For<ILookupNormalizer>(),
            new IdentityErrorDescriber(),
            Substitute.For<IServiceProvider>(),
            Substitute.For<ILogger<UserManager<ApplicationUser>>>());
        EmailSender = Substitute.For<IEmailSender>();
        Configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Application:PublicBaseUrl"] = "https://stockpilot.test"
            })
            .Build();
    }

    public UserManagementService CreateService() => new(
        UserManager,
        EmailSender,
        Configuration);

    public static CreateStaffUserRequestModel CreateRequest() => new()
    {
        UserName = "staff.user",
        Email = "staff.user@example.com",
        Password = "Password123!",
        FullName = "Staff User"
    };
}
