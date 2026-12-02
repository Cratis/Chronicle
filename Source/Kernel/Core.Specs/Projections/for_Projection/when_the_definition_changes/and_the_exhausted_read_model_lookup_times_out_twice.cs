// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_definition_changes;

public class and_the_exhausted_read_model_lookup_times_out_twice : given.a_projection_with_an_exhausted_subscription_budget
{
    readonly TimeoutException _firstTimeout = new();
    readonly TimeoutException _secondTimeout = new();
    Exception? _error;

    void Establish() => _readModelDefinitions.Get(_definition.ReadModel)
        .Returns(_ => Task.FromException<ReadModelDefinition>(_firstTimeout), _ => Task.FromException<ReadModelDefinition>(_secondTimeout));

    async Task Because()
    {
        await ReachTheLastSubscriptionCheck();
        _error = await Catch.Exception(_silo.TimerRegistry.FireAllAsync);
    }

    [Fact] void should_surface_the_second_timeout() => Assert.Same(_secondTimeout, _error);

    [Fact] void should_log_one_scoped_retry_warning() => ShouldHaveScopedLog(LogLevel.Warning, _firstTimeout);

    [Fact] void should_log_one_scoped_error() => ShouldHaveScopedLog(LogLevel.Error, _secondTimeout);

    [Fact] async Task should_stop_after_two_attempts() => await _readModelDefinitions.Received(2).Get(_definition.ReadModel);

    [Fact] void should_not_dispatch_a_replay_recommendation() => _recommendations.ReceivedCalls().ShouldBeEmpty();
}
