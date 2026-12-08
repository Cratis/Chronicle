// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Events;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Reducers.for_Reducers.when_the_observation_stream_fails;

public class and_the_reducer_reconnects : given.a_reducer_whose_stream_completes
{
    readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _second = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _waiting;

    protected override Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect => (_, token) =>
        (++_waiting == 1 ? _first : _second).Task.WaitAsync(token);

    void Establish()
    {
        var handler = Substitute.For<IReducerHandler>();
        handler.ReducerType.Returns(typeof(OtherReducer));
        handler.ReadModelType.Returns(typeof(OtherModel));
        handler.Id.Returns((ReducerId)"other-reducer");
        handler.EventSequenceId.Returns(EventSequences.EventSequenceId.Log);
        handler.EventTypes.Returns([new EventType("other-event", 1)]);
        handler.IsActive.Returns(true);
        handler.CancellationToken.Returns(_handlerCancellation.Token);
        _handlersByModelType[typeof(OtherModel)] = handler;
    }

    async Task Because()
    {
        await _reducers.Register();
        _services.Reducers.Observe(Arg.Any<IObservable<ReducerMessage>>(), Arg.Any<CallContext>())
            .Returns(_ => Observable.Never<ReduceOperationMessage>());
        _firstStream.OnError(new RpcException(new Status(StatusCode.Unavailable, "gone")));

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
        .Where(log => log.Level == LogLevel.Information && log.Id.Name == "ReducersReconnected")
        .Select(log => (int)log.Fields.Single(field => field.Key == "Count").Value!)
        .ShouldEqual([2]);

    [Fact] void should_log_individual_attempts_only_at_debug() => Logs()
        .Where(log => log.Id.Name == "ReconnectingReducer")
        .Select(log => log.Level)
        .ShouldEqual([LogLevel.Debug, LogLevel.Debug]);

    IEnumerable<(LogLevel Level, EventId Id, IReadOnlyList<KeyValuePair<string, object?>> Fields)> Logs() => _logger.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
        .Select(call => ((LogLevel)call.GetArguments()[0]!, (EventId)call.GetArguments()[1]!, (IReadOnlyList<KeyValuePair<string, object?>>)call.GetArguments()[2]!));

    class OtherReducer;
    record OtherModel;
}
