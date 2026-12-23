// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Reducers.for_ReducerDispatcher.when_dispatching;

public class and_the_delivery_carries_trace_context : given.a_reducer_dispatcher
{
    [Theory]
    [InlineData(ClientSpanNames.Legacy, true, null)]
    [InlineData(ClientSpanNames.Legacy, false, null)]
    [InlineData(ClientSpanNames.Legacy, false, "malformed")]
    [InlineData(ClientSpanNames.Legacy, false, "00_11111111111111111111111111111111_2222222222222222_01")]
    [InlineData(ClientSpanNames.Convention, true, null)]
    [InlineData(ClientSpanNames.Convention, false, null)]
    [InlineData(ClientSpanNames.Convention, false, "malformed")]
    [InlineData(ClientSpanNames.Convention, false, "00_11111111111111111111111111111111_2222222222222222_01")]
    public async Task should_use_the_delivered_parent_when_valid_and_the_ambient_parent_otherwise(ClientSpanNames names, bool valid, string? invalidValue)
    {
        var remoteTrace = ActivityTraceId.CreateRandom();
        var remoteParent = ActivitySpanId.CreateRandom();
        using var ambient = new Activity("caller")
            .SetParentId(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded)
            .Start();
        var expectedTrace = valid ? remoteTrace : ambient.TraceId;
        var expectedParent = valid ? remoteParent : ambient.SpanId;
        Activity? handle = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "reducer-dispatcher-specification",
            Sample = (ref _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == expectedTrace && activity.Kind == ActivityKind.Consumer) handle = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);
        _handler.OnNext(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<object?>(), Arg.Any<IServiceProvider>())
            .Returns(new ReduceResult(null, 1UL, [], string.Empty));
        var operation = OperationWith(1);
        operation.TraceParent = valid ? $"00-{remoteTrace}-{remoteParent}-01" : invalidValue;
        _dispatcher.SpanNames = names;

        await _dispatcher.Dispatch(_handler, operation, "ns", Publish);

        handle.ShouldNotBeNull();
        handle!.ParentSpanId.ShouldEqual(expectedParent);
    }
}
