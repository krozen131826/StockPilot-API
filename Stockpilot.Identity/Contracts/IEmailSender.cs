namespace Stockpilot.Identity.Contracts;

public interface IEmailSender
{
    Task SendEmailAsync(
        string to,
        string subject,
        string htmlContent);
}