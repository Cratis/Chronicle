// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Registrations;
using Orleans.TestKit;
using MetricKind = Cratis.Chronicle.Registrations.Telemetry.RegistrationKind;

namespace Cratis.Chronicle.Registrations.for_RegistrationInbox;

public class when_recording_a_terminal_outcome : given.an_inbox
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    RegistrationRoute.Origin _route;

    protected override void PrepareBeforeActivation()
    {
        _silo.AddService(_telemetry);
        _manager.RegisterShared(default!, default!, default, default, default, default).ReturnsForAnyArgs(_ =>
        {
            _route = RegistrationRoute.For(MetricKind.Projections);
            return Task.CompletedTask;
        });
        _telemetry.When(_ => _.DeferredCompletion(MetricKind.Projections, true)).Do(_ => _completed.TrySetResult());
    }

    async Task Because()
    {
        await Accept([CreateDefinition("applied")], "app");
        await _completed.Task.WaitAsync(TimeSpan.FromSeconds(3), TimeProvider.System);
    }

    [Fact] void should_count_the_persisted_completion_once() => _telemetry.Received(1).DeferredCompletion(MetricKind.Projections, true);
    [Fact] void should_persist_the_result_before_counting_it() => _intents.Intents.Single().State.ShouldEqual(RegistrationIntentState.Applied);
    [Fact] void should_attribute_the_apply_to_the_worker() => _route.ShouldEqual(RegistrationRoute.Origin.Deferred);
}
