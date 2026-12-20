// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Cratis.Chronicle.Server;

/// <summary>
/// Answers an HTTP request whose exception escaped every other handler with a generic Problem Details response.
/// </summary>
/// <remarks>
/// The response carries a trace id so the failure can be found in the server log, but never the exception's message,
/// type or stack, which can describe server internals. A request the server rejected as malformed keeps its client error
/// status (for example 413 for an oversized body); everything else is answered with 500. ASP.NET Core does not log an
/// exception that a handler reports as handled, so this handler logs it once, with the trace id the response carries.
/// Arc command and query results and gRPC status are produced before an exception can reach this handler, so they are
/// not affected.
/// </remarks>
/// <param name="problemDetails">The service writing Problem Details responses.</param>
/// <param name="logger">The logger for the failures this handler answers.</param>
internal sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>
    /// The title of a response to an unexpected server failure.
    /// </summary>
    internal const string Title = "An unexpected error occurred.";

    const string ProblemJsonContentType = "application/problem+json";

    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // A started response cannot be replaced, and a request the caller abandoned is not a server failure.
        // Returning false leaves both to the framework, which logs the exception itself.
        if (httpContext.Response.HasStarted ||
            (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested))
        {
            return false;
        }

        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        var status = StatusCodes.Status500InternalServerError;
        var title = Title;
        if (exception is BadHttpRequestException { StatusCode: >= 400 and < 500 } badRequest)
        {
            status = badRequest.StatusCode;
            title = ReasonPhrases.GetReasonPhrase(status);
            logger.RequestRejected(exception, status, traceId);
        }
        else
        {
            logger.UnhandledException(exception, traceId);
        }

        httpContext.Response.StatusCode = status;
        var details = new ProblemDetails
        {
            Status = status,
            Title = title
        };
        details.Extensions["traceId"] = traceId;

        // A caller whose Accept header excludes JSON (a browser asking for HTML) gets no body from the Problem Details
        // writers, so the same generic body is written directly: every handled failure carries its trace id.
        if (!await problemDetails.TryWriteAsync(new() { HttpContext = httpContext, ProblemDetails = details }))
        {
            details.Type ??= "about:blank";
            await httpContext.Response.WriteAsJsonAsync(details, options: null, contentType: ProblemJsonContentType, cancellationToken);
        }

        return true;
    }
}
