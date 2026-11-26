using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Moba.Server.Errors;

/// <summary>
/// Đổi <see cref="GameException"/> thành ProblemDetails có trường "code". Lỗi khác để middleware
/// mặc định trả 500, không lộ chi tiết.
/// </summary>
public sealed class GameExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        GameException? gameException = exception as GameException;
        if (gameException == null)
        {
            return false;
        }

        httpContext.Response.StatusCode = gameException.StatusCode;

        ProblemDetails problem = new ProblemDetails
        {
            Status = gameException.StatusCode,
            Title = gameException.Message
        };
        problem.Extensions["code"] = gameException.Code.ToString();

        ProblemDetailsContext context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        };
        return await problemDetailsService.TryWriteAsync(context);
    }
}
