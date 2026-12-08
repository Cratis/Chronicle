// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_observation_stream_fails;

public class and_the_reactor_reconnects : given.a_reactor_whose_stream_completes
{
    readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _second = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _waiting;

    protected override Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect => (_, token) =>
        (++_waiting == 1 ? _first : _second).Task.WaitAsync(token);

    async Task Establish() => await _reactors.Register<OtherReactor>();

    async Task Because()
    {
        await _reactors.Register();
        FailTheFirstStream(new RpcException(new Status(StatusCode.Unavailable, "gone")));

        _reconnectWork.Count.ShouldEqual(2);
        var first = _reconnectWork[0]();
        var second = _reconnectWork[1]();
        var deadline = TimeSpan.FromSeconds(5);
        try
        {
            _first.SetResult();
            await first.WaitAsync(deadline);
        }
        finally
        {
            _second.SetResult();
            await second.WaitAsync(deadline);
        }
    }

    [Fact] void should_summarize_both_reconnections_once() => Logs()
        .Where(log => log.Level == LogLevel.Information && log.Id.Name == "ReactorsReconnected")
        .Select(log => (int)log.Fields.Single(field => field.Key == "Count").Value!)
        .ShouldEqual([2]);

    [Fact] void should_log_individual_attempts_only_at_debug() => Logs()
        .Where(log => log.Id.Name == "ReconnectingReactor")
        .Select(log => log.Level)
        .ShouldEqual([LogLevel.Debug, LogLevel.Debug]);

    IEnumerable<(LogLevel Level, EventId Id, IReadOnlyList<KeyValuePair<string, object?>> Fields)> Logs() => _logger.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
        .Select(call => ((LogLevel)call.GetArguments()[0]!, (EventId)call.GetArguments()[1]!, (IReadOnlyList<KeyValuePair<string, object?>>)call.GetArguments()[2]!));

    void Destroy()
    {
        _reactors.Release();
        _firstStream.Dispose();
    }

    class OtherReactor : IReactor;
}
