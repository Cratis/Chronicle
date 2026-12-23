// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Services.Observation.Reactors.for_Reactors;

public class when_delivering_a_page_to_a_legacy_stream : given.two_observation_streams_for_the_same_connection
{
    const string Parent = "00-11111111111111111111111111111111-2222222222222222-01";
    readonly Dictionary<Key, TaskCompletionSource<ObserverSubscriberResult>> _completions = new()
    {
        ["first"] = new(TaskCreationOptions.RunContinuationsAsynchronously),
        ["second"] = new(TaskCreationOptions.RunContinuationsAsynchronously)
    };

    void Because() => _mediator.OnNextPage("reactor", "connection", "store", "namespace", [new("first", []), new("second", [])], _completions, traceParent: Parent);

    [Fact] void should_send_the_parent_with_each_partition() => _earlierDeliveries.Select(_ => _.TraceParent).ShouldContainOnly(Parent, Parent);
}
