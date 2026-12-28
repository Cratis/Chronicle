// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_shutdown_interrupts_the_reduction : given.a_reducer_dispatcher
{
    readonly CancellationTokenSource _shutdown = new();

    void Establish()
    {
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>())
            .Returns<Task<ReduceResult>>(async _ =>
            {
                await _shutdown.CancelAsync();
                return new ReduceResult(null, 3, ["cancelled"], "stack") { Error = new OperationCanceledException(_shutdown.Token) };
            });
    }

    async Task Because() => await _dispatcher.Dispatch(_handler, OperationWith(3, 4), "ns", Publish, cancellationToken: _shutdown.Token);

    void Destroy() => _shutdown.Dispose();

    [Fact] void should_not_publish_a_result() => _published.ShouldBeEmpty();

    [Fact] void should_not_log_a_warning_or_error() =>
        _logger.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)_.GetArguments()[0]! >= LogLevel.Warning).ShouldEqual(0);
}
