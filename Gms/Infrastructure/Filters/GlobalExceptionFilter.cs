using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Gms.Data;
using Gms.Infrastructure.Auth;
using Gms.Models;
using Gms.Models.Dto;

namespace Gms.Infrastructure.Filters;

// Logs to error_log with a reference code and returns a generic 500; details never reach the client.
public class GlobalExceptionFilter(
    ErrorLogRepository errorLog, IModelMetadataProvider metadataProvider, ILogger<GlobalExceptionFilter> logger)
    : IAsyncExceptionFilter
{
    private const string RefAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public async Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.Exception is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.RaiseException } rule && AppCookieEvents.IsApi(context.HttpContext.Request))
        {
            context.Result = new BadRequestObjectResult(ApiResponse.Fail(rule.MessageText));
            context.ExceptionHandled = true;
            return;
        }

        var refCode = RandomNumberGenerator.GetString(RefAlphabet, 8);
        var http = context.HttpContext;
        logger.LogError(context.Exception, "Unhandled exception. Reference {RefCode}", refCode);

        try
        {
            await errorLog.LogAsync(
                refCode,
                ReadLong(http.User, AppClaims.TenantId),
                ReadLong(http.User, AppClaims.UserId),
                http.Request.Method,
                http.Request.Path + http.Request.QueryString,
                context.Exception.Message,
                context.Exception.ToString(),
                http.Connection.RemoteIpAddress?.ToString(),
                http.Request.Headers.UserAgent.ToString());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not write error_log for reference {RefCode}", refCode);
        }

        var message = $"Something went wrong. Reference: {refCode}";
        if (AppCookieEvents.IsApi(http.Request))
        {
            context.Result = new ObjectResult(ApiResponse.Fail(message)) { StatusCode = StatusCodes.Status500InternalServerError };
        }
        else
        {
            context.Result = new ViewResult
            {
                ViewName = "Error",
                StatusCode = StatusCodes.Status500InternalServerError,
                ViewData = new ViewDataDictionary(metadataProvider, context.ModelState)
                {
                    Model = new ErrorViewModel { RefCode = refCode }
                }
            };
        }

        context.ExceptionHandled = true;
    }

    private static long? ReadLong(ClaimsPrincipal user, string claim) =>
        long.TryParse(user.FindFirstValue(claim), out var value) ? value : null;
}
