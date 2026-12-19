// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Recommendations;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Webhooks.for_Webhook.when_the_definition_changes;

public class and_a_later_definition_supersedes_the_failing_replay : given.a_webhook_grain_with_replay_on_definition_change
{
    readonly List<string> _started = [];
    string _laterChangeId = string.Empty;
    int _calls;

    async Task Establish()
    {
        _namespacesGrain.GetAll().Returns([new("namespace")]);
        var observer = Substitute.For<IObserver>();
        observer.ReplayForDefinitionChange(Arg.Any<DefinitionChangeReplayRequest>()).Returns(call =>
        {
            var request = call.Arg<DefinitionChangeReplayRequest>();
            if (++_calls == 1)
            {
                return Task.FromException<DefinitionChangeReplay>(new TimeoutException());
            }

            _started.Add(request.ChangeId);
            return Task.FromResult(new DefinitionChangeReplay(DefinitionChangeReplayOutcome.Started, JobId.New(), request.ChangeId));
        });
        _silo.AddProbe(_ => observer);
        await _grain.SetDefinition(_definition);
    }

    async Task Because()
    {
        await _silo.TimerRegistry.FireAllAsync();

        var later = _definition with { Target = _definition.Target with { Url = new("https://example.com/later") } };
        _laterChangeId = DefinitionChangeIdentity.For(later);
        await _grain.SetDefinition(later);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_start_only_the_later_replay() => _started.ShouldContainOnly(_laterChangeId);
}
