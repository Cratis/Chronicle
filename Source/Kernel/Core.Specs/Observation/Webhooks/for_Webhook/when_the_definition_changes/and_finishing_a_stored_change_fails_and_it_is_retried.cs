// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_finishing_a_stored_change_fails_and_it_is_retried : given.a_webhook_grain_with_replay_on_definition_change
{
    readonly List<string> _started = [];

    async Task Establish()
    {
        var calls = 0;
        _namespacesGrain.GetAll().Returns(_ => ++calls == 1
            ? Task.FromException<IEnumerable<EventStoreNamespaceName>>(new TimeoutException())
            : Task.FromResult<IEnumerable<EventStoreNamespaceName>>([new("namespace")]));
        var observer = Substitute.For<IObserver>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            _started.Add(request.ChangeId);
            return new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId);
        });
        _silo.AddProbe(_ => observer);
        await Catch.Exception(() => _grain.SetDefinition(_definition));
    }

    async Task Because()
    {
        await _grain.SetDefinition(_definition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_still_replay_the_change_once() => _started.ShouldContainOnly(DefinitionChangeIdentity.For(_definition));
}
