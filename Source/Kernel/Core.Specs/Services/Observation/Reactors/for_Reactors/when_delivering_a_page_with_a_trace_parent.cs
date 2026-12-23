// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Services.Observation.Reactors.for_Reactors;

public class when_delivering_a_page_with_a_trace_parent : given.a_page_observation_stream
{
    const string Parent = "00-11111111111111111111111111111111-2222222222222222-01";
    readonly Dictionary<Key, TaskCompletionSource<ObserverSubscriberResult>> _completions = new()
    {
        ["first"] = new(TaskCreationOptions.RunContinuationsAsynchronously),
        ["second"] = new(TaskCreationOptions.RunContinuationsAsynchronously)
    };

    void Because() => _deliverPage([new("first", []), new("second", [])], _completions, null, Concepts.Observation.ObservationOrigin.Live, Parent);

    [Fact] void should_send_one_parent_with_the_whole_page() => _deliveries.Single().TraceParent.ShouldEqual(Parent);
}
