// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering;

public class and_the_read_model_is_stored_in_an_external_service_that_cannot_be_replayed : given.a_projections_manager_grain
{
    void Establish()
    {
        _readModelDefinitions =
        [
            CreateReadModelDefinition("no-replay") with { Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: new("CustomersApi", "Put", Read: "Get", Replay: ExternalServiceReplay.None)) },
            CreateReadModelDefinition("replay") with { Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: new("CustomersApi", "Put", Read: "Get", Replay: ExternalServiceReplay.Allowed)) },
            CreateReadModelDefinition("ordinary")
        ];
    }

    async Task Because() => await _grain.Register([CreateDefinition("no-replay-projection", "no-replay"), CreateDefinition("replay-projection", "replay"), CreateDefinition("ordinary-projection", "ordinary")]);

    [Fact] void should_subscribe_the_observer_of_the_projection_that_cannot_be_replayed_as_not_replayable() => Subscriptions(isReplayable: false).ShouldEqual(1);
    [Fact] void should_subscribe_the_others_as_replayable() => Subscriptions(isReplayable: true).ShouldEqual(2);

    int Subscriptions(bool isReplayable) => _observerGrain.ReceivedCalls()
        .Count(call => call.GetMethodInfo().Name == "Subscribe" &&
            call.GetArguments().Length > 4 &&
            call.GetArguments()[4] is bool replayable &&
            replayable == isReplayable &&
            call.GetArguments()[0] is ObserverType.Projection);
}
