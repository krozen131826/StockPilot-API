using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Stockpilot.Identity.Models;
using System.Text;
using System.Text.Json;
using Stockpilot.Identity.Contracts;
using Stockpilot.Identity.Services;

namespace Stockpilot.Identity;

public static class AddIdentityServiceRegistration
{
    public static IServiceCollection AddIdentityServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection("JwtSettings"))
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.SecretKey),
                "JWT configuration setting 'JwtSettings:SecretKey' is required and cannot be empty or whitespace.")
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.SecretKey) &&
                Encoding.UTF8.GetByteCount(settings.SecretKey) >= 32,
                "JWT configuration setting 'JwtSettings:SecretKey' must be at least 32 bytes when encoded.")
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.Issuer),
                "JWT configuration setting 'JwtSettings:Issuer' is required and cannot be empty or whitespace.")
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.Audience),
                "JWT configuration setting 'JwtSettings:Audience' is required and cannot be empty or whitespace.")
            .Validate(settings => settings.ExpirationInDays > 0,
                "JWT configuration setting 'JwtSettings:ExpirationInDays' must be greater than zero.")
            .ValidateOnStart();

        services.AddDbContext<StockpilotIdentityDbContext>(opt => opt.UseNpgsql(configuration.GetConnectionString("IdentityConnection")));

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
               .AddEntityFrameworkStores<StockpilotIdentityDbContext>()
               .AddDefaultTokenProviders();

        services.AddScoped<AuthenticationService>();

        services.AddHttpClient<IEmailSender, ResendEmailSenderService>();

        services.AddScoped<IUserManagementService, UserManagementService>();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        }).AddJwtBearer(options =>
        {
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
            };
            options.Events = new JwtBearerEvents()
            {
                OnAuthenticationFailed = c =>
                {
                    c.NoResult();
                    c.Response.StatusCode = 401;
                    c.Response.ContentType = "text/plain";
                    return c.Response.WriteAsync("Invalid token");
                },
                OnChallenge = context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode = 401;
                    context.Response.ContentType = "application/json";
                    var result = JsonSerializer.Serialize("401 Not authorized");
                    return context.Response.WriteAsync(result);
                },
                OnForbidden = context =>
                {
                    context.Response.StatusCode = 403;
                    context.Response.ContentType = "application/json";
                    var result = JsonSerializer.Serialize("403 Not authorized");
                    return context.Response.WriteAsync(result);
                }
            };
        });

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .PostConfigure<IOptions<JwtSettings>>((options, jwtSettings) =>
            {
                options.TokenValidationParameters.ValidIssuer = jwtSettings.Value.Issuer;
                options.TokenValidationParameters.ValidAudience = jwtSettings.Value.Audience;
                options.TokenValidationParameters.IssuerSigningKey =
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Value.SecretKey));
            });

        services.AddAuthorization();

        return services;
    }
}