// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

[PerFactSpecificationLifecycle]
public class when_the_kernel_call_fails_as_it_starts : given.a_channel_whose_first_kernel_call_fails_as_it_starts
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_surface_the_kernel_error_and_open_the_next_stream_on_a_new_call(bool observeThrows)
    {
        if (observeThrows)
        {
            ThrowFromObserve();
        }

        var firstError = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var first = _channel.ObserveReactor(Observable.Never<ReactorMessage>(), CancellationToken.None)
            .Subscribe(_ => { }, error => firstError.TrySetResult(error));
        var deadline = TimeSpan.FromSeconds(5);
        var error = await firstError.Task.WaitAsync(deadline);
        ReferenceEquals(error, _kernelError).ShouldBeTrue();

        using var messages = new Subject<ReactorMessage>();
        var delivery = new TaskCompletionSource<EventsToObserve>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var next = _channel.ObserveReactor(messages, CancellationToken.None)
            .Subscribe(value => delivery.TrySetResult(value), failure => delivery.TrySetException(failure));
        messages.OnNext(new(new(new RegisterReactor { Reactor = new ReactorDefinition { ReactorId = "next" } })));

        _calls.ShouldEqual(2);
        var write = (await _write.Task.WaitAsync(deadline)).Messages.Single();
        write.Reactor!.Content.Value0!.Reactor.ReactorId.ShouldEqual("next");
        _server.OnNext(new() { StreamId = write.StreamId, Sequence = 1, Reactor = new() { Partition = "next" } });
        (await delivery.Task.WaitAsync(deadline)).Partition.ShouldEqual("next");
    }
}
