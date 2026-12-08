// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_its_lifetime_has_ended : given.a_channel_over_a_scripted_kernel
{
    Exception _error;

    void Establish() => _channel = new(_kernel, NullLogger<MultiplexedObservationChannel>.Instance)
    {
        CoalesceDelay = TimeSpan.Zero,
        Lifetime = new CancellationToken(canceled: true)
    };

    async Task Because()
    {
        var error = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stream = _channel.ObserveReactor(Observable.Never<ReactorMessage>(), CancellationToken.None)
            .Subscribe(_ => { }, failure => error.TrySetResult(failure));
        _error = await error.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_fail_the_stream_as_cancelled() => _error.ShouldBeOfExactType<OperationCanceledException>();
    [Fact] void should_not_start_a_kernel_call() => _calls.ShouldBeEmpty();
}
