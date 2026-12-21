// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.for_CommandExecutor.when_executing;

public class and_the_handler_fails : given.a_command_pipeline
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_return_a_generic_failure_and_log_the_original(bool typedResponse)
    {
        var exception = new InvalidOperationException("Internal detail", new ArgumentException("Underlying detail"));
        var pipelineResult = CommandResult.Error(_correlationId, exception);
        pipelineResult.ExceptionStackTrace = "Internal stack";
        var logger = new RecordingLogger();
        var context = new CommandContext(_correlationId, _command.GetType(), _command, [], new CommandContextValues());
        var mapper = new NamespaceCommandExceptionMapper();
        var responseResult = new CommandResult<string>(_correlationId, null);
        responseResult.MergeWith(pipelineResult);
        _pipeline.Execute(_command, Arg.Any<ValidationResultSeverity?>()).Returns(call =>
        {
            mapper.TryMap(context, exception, out _);
            return pipelineResult;
        });
        _pipeline.Execute<string>(_command, Arg.Any<ValidationResultSeverity?>()).Returns(call =>
        {
            mapper.TryMap(context, exception, out _);
            return responseResult;
        });

        using var logging = CommandExecutor.BeginLogging(logger);
        var (success, correlationId, messages, stackTrace) = typedResponse ? await ExecuteWithResponse() : await Execute();

        success.ShouldBeFalse();
        correlationId.ShouldEqual(_correlationId.Value);
        messages.ShouldEqual<string>([Arc.ExceptionDetailRedactor.RedactedMessage]);
        stackTrace.ShouldBeEmpty();
        logger.Entries.Exists(entry => ReferenceEquals(entry.Exception, exception) && entry.CorrelationId == correlationId).ShouldBeTrue();
    }

    async Task<(bool Success, Guid CorrelationId, IList<string> Messages, string StackTrace)> Execute()
    {
        var result = await CommandExecutor.Execute(_pipeline, _command);
        return (result.IsSuccess, result.CorrelationId, result.ExceptionMessages, result.ExceptionStackTrace);
    }

    async Task<(bool Success, Guid CorrelationId, IList<string> Messages, string StackTrace)> ExecuteWithResponse()
    {
        var result = await CommandExecutor.Execute<string, string>(_pipeline, _command, response => response);
        return (result.IsSuccess, result.CorrelationId, result.ExceptionMessages, result.ExceptionStackTrace);
    }

    sealed class RecordingLogger : ILogger
    {
        public List<(Exception? Exception, Guid? CorrelationId)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error && state is IReadOnlyList<KeyValuePair<string, object?>> fields)
            {
                Entries.Add((exception, fields.FirstOrDefault(field => field.Key == "CorrelationId").Value as Guid?));
            }
        }
    }
}
