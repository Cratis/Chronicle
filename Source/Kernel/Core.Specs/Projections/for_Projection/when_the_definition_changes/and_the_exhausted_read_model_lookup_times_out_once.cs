// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_exhausted_read_model_lookup_times_out_once : given.a_projection_with_an_exhausted_subscription_budget
{
    readonly TimeoutException _timeout = new();

    void Establish() => _readModelDefinitions.Get(_definition.ReadModel)
        .Returns(_ => Task.FromException<ReadModelDefinition>(_timeout), _ => Task.FromResult(_readModelDefinition));

    async Task Because()
    {
        await ReachTheLastSubscriptionCheck();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_log_one_scoped_retry_warning() => ShouldHaveScopedLog(LogLevel.Warning, _timeout);

    [Fact] async Task should_retry_the_lookup_once() => await _readModelDefinitions.Received(2).Get(_definition.ReadModel);

    [Fact]
    async Task should_dispatch_one_replay_recommendation() => await _recommendations.Received(1)
        .Add<IReplayCandidateRecommendation, ReplayCandidateRequest>(Arg.Any<RecommendationDescription>(), Arg.Is<ReplayCandidateRequest>(_ => _.ObserverKey.Namespace == _namespace));
}
