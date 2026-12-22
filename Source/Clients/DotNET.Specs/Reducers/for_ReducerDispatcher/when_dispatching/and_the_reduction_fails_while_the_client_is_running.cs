// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

/// <summary>A genuine failure, even a cancellation, while the client is not shutting down is still recorded and logged as an error.</summary>
public class and_the_reduction_fails_while_the_client_is_running : given.a_reducer_dispatcher
{
    ActivityListener _listener;
    ActivityTraceId _trace;
    Activity _handle;

    void Establish()
    {
        _listener = new()
        {
            ShouldListenTo = _ => true,
            Sample = (ref _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == _trace && activity.OperationName == "client.reducer.handle") _handle = activity;
            }
        };
        ActivitySource.AddActivityListener(_listener);
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>())
            .Returns(new ReduceResult(null, 3, ["boom"], "stack")
            {
                ExceptionType = typeof(OperationCanceledException).FullName,
                Error = new OperationCanceledException("a genuine cancellation, not a shutdown")
            });
    }

    async Task Because()
    {
        using var root = new Activity("caller").Start();
        _trace = root.TraceId;
        await _dispatcher.Dispatch(_handler, OperationWith(3, 4), "ns", Publish, cancellationToken: CancellationToken.None);
    }

    void Destroy() => _listener.Dispose();

    [Fact] void should_publish_the_failure() => _published[0].State.ShouldEqual(ObservationState.Failed);

    [Fact] void should_record_the_failure_on_the_span() => _handle.Status.ShouldEqual(ActivityStatusCode.Error);

    [Fact] void should_log_the_failure_as_an_error() =>
        _logger.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)_.GetArguments()[0]! == LogLevel.Error).ShouldEqual(1);
}
