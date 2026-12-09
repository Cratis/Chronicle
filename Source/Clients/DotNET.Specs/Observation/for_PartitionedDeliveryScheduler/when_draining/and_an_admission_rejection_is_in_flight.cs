// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_draining;

public class and_an_admission_rejection_is_in_flight : given.a_scheduler
{
    bool _disposedDuringRejection;

    async Task Because()
    {
        var rejecting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRejection = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rejection = ScheduleRejectable("a", "stale", Now, Reject);
        await rejecting.Task.WaitAsync(_deadline);

        var disposal = DrainAndDispose();
        _disposedDuringRejection = disposal.IsCompleted;
        await ScheduleRejectable("b", "after-stop", Now).WaitAsync(_deadline);
        releaseRejection.SetResult();
        await Task.WhenAll(disposal, rejection).WaitAsync(_deadline);

        Task Reject()
        {
            rejecting.SetResult();
            return releaseRejection.Task;
        }
    }

    [Fact] void should_await_the_admission_rejection_before_disposing() => _disposedDuringRejection.ShouldBeFalse();
    [Fact] void should_not_send_rejections_after_stop() => RejectedWith("after-stop").ShouldBeEmpty();
}
