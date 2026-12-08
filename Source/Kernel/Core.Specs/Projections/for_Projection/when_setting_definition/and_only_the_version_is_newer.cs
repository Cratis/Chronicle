// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_Projection.when_setting_definition;

public class and_only_the_version_is_newer : given.a_projection_adding_historical_event_mappings
{
    void Establish()
    {
        _stored = _stored with { Version = "1.0.0" };
        _stateStorage.State = _stored;
        _comparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    Task Because() => _grain.SetDefinition(_stored with { Version = "1.1.0" });

    [Fact] async Task should_store_the_new_version() => (await _grain.GetDefinition()).Version.ShouldEqual("1.1.0");
    [Fact] async Task should_write_the_state_once() => await _stateStorage.Received(1).WriteStateAsync();
    [Fact] void should_not_schedule_a_replay() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    [Fact] void should_not_call_the_observer() => _observer.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_notify_subscribers() => _subscriber.ReceivedCalls().ShouldBeEmpty();
}
