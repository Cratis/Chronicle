// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Registrations;
using Orleans.TestKit;
using MetricKind = Cratis.Chronicle.Registrations.Telemetry.RegistrationKind;

namespace Cratis.Chronicle.Registrations.for_RegistrationInbox;

public class and_the_revision_is_stale : given.an_inbox
{
    readonly IRegistrationTelemetry _telemetry = Substitute.For<IRegistrationTelemetry>();
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _attempts;

    protected override void PrepareBeforeActivation()
    {
        _silo.AddService(_telemetry);
        _manager.RegisterShared(default!, default!, default, default, default, default).ReturnsForAnyArgs(_ =>
        {
            if (Interlocked.Increment(ref _attempts) != 1)
            {
                return Task.CompletedTask;
            }

            _started.SetResult();
            return _release.Task;
        });
        _telemetry.When(_ => _.DeferredCompletion(MetricKind.Projections, true)).Do(_ => _completed.TrySetResult());
    }

    async Task Because()
    {
        await Accept([CreateDefinition("first")], "app");
        await _started.Task.WaitAsync(TimeSpan.FromSeconds(3), TimeProvider.System);
        await Accept([CreateDefinition("replacement")], "app");
        _release.SetResult();
        await _completed.Task.WaitAsync(TimeSpan.FromSeconds(3), TimeProvider.System);
        await WaitUntil(() => Volatile.Read(ref _attempts) == 2 && _intents.Intents.Single().State == RegistrationIntentState.Applied);
    }

    [Fact] void should_only_count_the_replacement() => _telemetry.Received(1).DeferredCompletion(MetricKind.Projections, true);
}
