// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.Migrations.for_MigrateExistingEventsForTypeStep.when_performing;

public class and_stopped_while_recording_the_scan_marker : given.the_job_step
{
    readonly WaitingActivation _activation = new();
    Catch<JobStepResult> _result;

    void Establish() => _stateStorage.State.ScanClosed = true;

    async Task Because()
    {
        var run = _jobStep.BeginTestRun(_activation);
        var performing = run.Perform(new MigrateExistingEventsForTypeStepState { EventTypeId = _eventTypeId });
        var recording = await _activation.Posted.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        run.Stop();
        _activation.Execute(recording);
        _result = await performing;
    }

    [Fact] void should_report_cancellation_without_a_partial_result() =>
        (_result.GetResult().TryGetError(out var error) && error.Cancelled && !error.HasPartialResult).ShouldBeTrue();

    sealed class WaitingActivation : TaskScheduler
    {
        readonly TaskCompletionSource<Task> _posted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<Task> Posted => _posted.Task;

        public void Execute(Task task) => TryExecuteTask(task);

        protected override IEnumerable<Task>? GetScheduledTasks() => null;

        protected override void QueueTask(Task task) => _posted.SetResult(task);

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;
    }
}
