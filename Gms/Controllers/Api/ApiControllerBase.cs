using Microsoft.AspNetCore.Mvc;
using Gms.Models.Dto;

namespace Gms.Controllers.Api;

// Common base for API controllers: JSON only, ApiResponse envelope.
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    // 200 on success, 400 with the message otherwise.
    protected IActionResult Reply<T>(ApiResponse<T> response) =>
        response.Success ? Ok(response) : BadRequest(response);

    protected IActionResult NotFoundReply(string message = "Record not found.") =>
        NotFound(ApiResponse.Fail(message));

    // A deliberate SQL rule error (RAISE ... ERRCODE 'P0001') becomes a 400 with its message.
    protected async Task<IActionResult> WithSqlRules(Func<Task<IActionResult>> work)
    {
        try
        {
            return await work();
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.RaiseException)
        {
            return BadRequest(ApiResponse.Fail(ex.MessageText));
        }
    }
}
