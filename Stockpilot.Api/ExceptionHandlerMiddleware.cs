using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Stockpilot.Application.Exceptions;

namespace Stockpilot.Api;

public class ExceptionHandlerMiddleware : IExceptionHandler
{
    private readonly ILogger<ExceptionHandlerMiddleware> _logger;

    public ExceptionHandlerMiddleware(
        ILogger<ExceptionHandlerMiddleware> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {

        _logger.LogError(exception,"An unhandled exception occurred while processing the request.");

        var problemDetails = exception switch
        {
            ValidationExceptions ve => new ProblemDetails
            {
                Title = "ValidationErrors",
                Detail = "Error Validating Request",
                Type = "Validation Errors",
                Status = StatusCodes.Status400BadRequest,
                Extensions = new Dictionary<string, object?>
                {
                    {"errors", ve.ValidationErrors }
                }
            },
            BadRequestExceptions br => new ProblemDetails
            {
                Title = "BadRequestException",
                Detail = br.Message,
                Type = "Bad Request",
                Status = StatusCodes.Status400BadRequest,
            },
            NotFoundExceptions nf => new ProblemDetails
            {
                Title = "NotFoundException",
                Detail = nf.Message,
                Type = "Not Found",
                Status = StatusCodes.Status404NotFound,
            },
            UnAuthorizedExceptions ua => new ProblemDetails
            {
                Title = "UnauthorizedException",
                Detail = ua.Message,
                Type = "Unauthorized",
                Status = StatusCodes.Status401Unauthorized,
            },
            ConflictExceptions ce => new ProblemDetails
            {
                Title = "ConflictException",
                Detail = ce.Message,
                Type = "Conflict",
                Status = StatusCodes.Status409Conflict,
            },
            _ => new ProblemDetails
            {
                Title = "ServerError",
                Type = "Internal Server Error",
                Status = StatusCodes.Status500InternalServerError,
            },
        };

        httpContext.Response.StatusCode = problemDetails.Status!.Value;

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}
