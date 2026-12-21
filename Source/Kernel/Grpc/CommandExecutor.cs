// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Setup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ValidationResult = Cratis.Chronicle.Contracts.Validation.ValidationResult;
using ValidationResultSeverity = Cratis.Chronicle.Contracts.Validation.ValidationResultSeverity;

namespace Cratis.Chronicle.Services;

/// <summary>
/// Executes kernel commands through the Arc <see cref="ICommandPipeline"/> - the same authorization,
/// validation, and handler pipeline the HTTP surface runs - and maps the outcome onto the wire-level
/// <see cref="Contracts.Commands.CommandResult"/>.
/// </summary>
/// <remarks>
/// The pipeline owns validator discovery and resolution, so a <c language="csharp">CommandValidator&lt;T&gt;</c> with
/// constructor dependencies behaves identically on both transports. Each execution uses the pipeline's
/// scope-free form, which creates and disposes a dedicated service scope per invocation - the handler's
/// parameters resolve from that scope exactly as they do for an HTTP request. Each execution is marked as a kernel
/// command (see <see cref="KernelCommandExecution"/>), so a host the kernel shares with an application can keep the
/// application's command extension points away from it.
/// </remarks>
internal static partial class CommandExecutor
{
    static readonly AsyncLocal<ILogger?> _callLogger = new();

    /// <summary>Supplies the host logger during a gRPC call.</summary>
    /// <param name="logger">The logger for command failures.</param>
    /// <returns>A scope that restores the previous logger.</returns>
    internal static IDisposable BeginLogging(ILogger logger)
    {
        var scope = new LoggingScope(_callLogger.Value);
        _callLogger.Value = logger;
        return scope;
    }

    /// <summary>
    /// Executes a command through the pipeline, capturing the outcome.
    /// </summary>
    /// <param name="pipeline">The <see cref="ICommandPipeline"/> to execute through.</param>
    /// <param name="command">The command to execute.</param>
    /// <returns>The <see cref="Contracts.Commands.CommandResult"/> describing the outcome.</returns>
    internal static async Task<Contracts.Commands.CommandResult> Execute(ICommandPipeline pipeline, object command)
    {
        var (result, exceptionMessages) = await ExecutePipeline(() => pipeline.Execute(command));
        return new Contracts.Commands.CommandResult
        {
            CorrelationId = result.CorrelationId,
            IsAuthorized = result.IsAuthorized,
            AuthorizationFailureReason = result.AuthorizationFailureReason ?? string.Empty,
            ValidationResults = [.. result.ValidationResults.Select(ToContract)],
            ExceptionMessages = exceptionMessages
        };
    }

    /// <summary>
    /// Executes a command that produces a response through the pipeline, capturing the outcome.
    /// </summary>
    /// <param name="pipeline">The <see cref="ICommandPipeline"/> to execute through.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="mapResponse">Maps the domain response the handler produced onto its contract shape.</param>
    /// <typeparam name="TDomainResponse">Type of response the command's handler produces.</typeparam>
    /// <typeparam name="TResponse">Type of contract response the command produces.</typeparam>
    /// <returns>The <see cref="Contracts.Commands.CommandResult{TResponse}"/> describing the outcome.</returns>
    internal static async Task<Contracts.Commands.CommandResult<TResponse>> Execute<TDomainResponse, TResponse>(
        ICommandPipeline pipeline,
        object command,
        Func<TDomainResponse, TResponse> mapResponse)
    {
        var (result, exceptionMessages) = await ExecutePipeline(() => pipeline.Execute<TDomainResponse>(command));
        var contractResult = new Contracts.Commands.CommandResult<TResponse>
        {
            CorrelationId = result.CorrelationId,
            IsAuthorized = result.IsAuthorized,
            AuthorizationFailureReason = result.AuthorizationFailureReason ?? string.Empty,
            ValidationResults = [.. result.ValidationResults.Select(ToContract)],
            ExceptionMessages = exceptionMessages
        };

        if (exceptionMessages.Count == 0 && result.Response is not null)
        {
            contractResult.Response = mapResponse(result.Response);
        }

        return contractResult;
    }

    static async Task<(TResult Result, IList<string> ExceptionMessages)> ExecutePipeline<TResult>(Func<Task<TResult>> execute)
        where TResult : CommandResult
    {
        var logger = _callLogger.Value;
        IReadOnlyList<string> publicCodes = [];
        using var kernelCommand = KernelCommandExecution.Begin((context, exception, codes) =>
        {
            publicCodes = codes;
            logger ??= context.ServiceProvider?.GetService<ILoggerFactory>()?.CreateLogger(typeof(CommandExecutor).FullName!);
            if (logger is not null) CommandExecutionFailed(logger, exception, context.CorrelationId.Value);
        });
        var result = await execute();
        if (!result.HasExceptions) return (result, []);

        // Literal namespace outcomes are part of the command contract and may be acted upon by clients.
        if (result.ExceptionMessages.SequenceEqual(publicCodes)) return (result, [.. publicCodes]);

        // Other pipeline stages can append failures directly to a result. Log any detail retained there as well.
        Arc.ExceptionDetailRedactor.Redact(result, false, logger ?? NullLogger.Instance);
        return (result, [Arc.ExceptionDetailRedactor.RedactedMessage]);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Command execution failed (correlation id: {CorrelationId})")]
    static partial void CommandExecutionFailed(ILogger logger, Exception exception, Guid correlationId);

    static ValidationResult ToContract(Arc.Validation.ValidationResult result) => new()
    {
        Severity = result.Severity switch
        {
            Arc.Validation.ValidationResultSeverity.Information => ValidationResultSeverity.Information,
            Arc.Validation.ValidationResultSeverity.Warning => ValidationResultSeverity.Warning,
            Arc.Validation.ValidationResultSeverity.Error => ValidationResultSeverity.Error,
            _ => ValidationResultSeverity.Unknown
        },
        Message = result.Message,
        Members = [.. result.Members]
    };

    sealed class LoggingScope(ILogger? previous) : IDisposable
    {
        public void Dispose() => _callLogger.Value = previous;
    }
}
