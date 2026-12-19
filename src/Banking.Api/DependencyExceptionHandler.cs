using Banking.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Banking.Api;

/// <summary>Tradueix fallades de dependències a respostes HTTP 503 sense exposar credencials.</summary>
public sealed class DependencyExceptionHandler(IProblemDetailsService problems,
    ILogger<DependencyExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>Identifica errors de SQL o de publicació no confirmada.</summary>
    public static bool IsDependencyFailure(Exception exception) =>
        exception is SqlException or DependencyUnavailableException ||
        exception is DbUpdateException { InnerException: SqlException };

    /// <summary>Escriu una resposta ProblemDetails per a una fallada de dependència.</summary>
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (!IsDependencyFailure(exception)) return false;
        logger.LogWarning("Dependency unavailable ({FailureType}), HTTP request {RequestId}", exception.GetType().Name, context.TraceIdentifier);
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = 503, Title = "Banking dependency unavailable",
                Detail = exception is DependencyUnavailableException ? exception.Message : "SQL Server is unavailable."
            }
        });
    }
}
