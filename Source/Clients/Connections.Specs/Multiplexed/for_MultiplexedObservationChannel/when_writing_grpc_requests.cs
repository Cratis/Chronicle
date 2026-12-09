// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Multiplexed;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_writing_grpc_requests : given.a_scripted_grpc_observation_call
{
    readonly TaskCompletionSource _finishInput = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _secondWriteStartedBeforeFirstCompleted;
    bool _completedRequestsBeforeDisposing;

    async Task Because()
    {
        var shutdown = Transport.Open(_ => Writes(), _ => { }, _ => { }, CancellationToken.None);
        try
        {
            await _firstWrite.Task.WaitAsync(_deadline);
            _secondWriteStartedBeforeFirstCompleted = _secondWrite.Task.IsCompleted;
            _finishFirstWrite.SetResult();
            await _secondWrite.Task.WaitAsync(_deadline);

            shutdown(true);
            _finishInput.SetResult();
            _completedRequestsBeforeDisposing = await _disposedAfterCompletingRequests.Task.WaitAsync(_deadline);
        }
        finally
        {
            _finishInput.TrySetResult();
            shutdown(false);
        }
    }

    /// <summary>Produces both batches before the spec releases the first write.</summary>
    /// <returns>The two batches.</returns>
    async IAsyncEnumerable<MultiplexedClientMessage> Writes()
    {
        yield return new();
        yield return new();
        await _finishInput.Task;
    }

    [Fact] void should_await_the_first_write_before_starting_the_second() => _secondWriteStartedBeforeFirstCompleted.ShouldBeFalse();
    [Fact] void should_complete_the_request_stream_before_disposing_on_normal_shutdown() => _completedRequestsBeforeDisposing.ShouldBeTrue();
}
