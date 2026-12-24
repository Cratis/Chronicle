// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Diagnostics.for_ReplayWaitDiagnostics;

public class when_a_step_failed_with_a_known_message : Specification
{
    const string RedactedText = "SampleOnly";
    const string SinkWrite = $"Sink write failed for 1 partition(s): partition {RedactedText} at sequence number 2";

    [Theory]
    [InlineData("Delivery expired before dispatch", "delivery expired before dispatch")]
    [InlineData("Abandoned delivery result discarded", "abandoned delivery discarded")]
    [InlineData("Task was cancelled", "delivery cancelled")]
    [InlineData("The reducer pipeline is not available", "reducer pipeline not available")]
    [InlineData("The client did not answer for the partition", "client did not answer")]
    [InlineData("The subscriber did not answer for the partition", "subscriber did not answer")]
    [InlineData(SinkWrite, "sink write failed")]
    [InlineData($"{SinkWrite}: MongoDB write error 11000 (DuplicateKey): {RedactedText}", "sink write failed, duplicate key")]
    [InlineData($"{SinkWrite}: MongoDB write error 112 (Uncategorized): {RedactedText}", "sink write failed, write conflict")]
    [InlineData($"{SinkWrite}: MongoDB write error 1120 (Uncategorized): {RedactedText}", "sink write failed, other MongoDB write error")]
    [InlineData($"{SinkWrite}: MongoDB bulk write outcome unknown ({RedactedText})", "sink write failed, outcome unknown")]
    async Task should_name_the_failure_without_printing_the_message(string message, string label)
    {
        var error = await Fail(message);

        error.Message.ShouldContain($"status=Failed failure: {label} history=");
        error.Message.ShouldNotContain(RedactedText);
    }

    static async Task<ReplayWaitDidNotComplete> Fail(string message)
    {
        var job = new Job(Substitute.For<IEventStore>()) { Id = Guid.NewGuid(), Type = "ReplayObserverPartition", Status = JobStatus.CompletedWithFailures };
        var step = new JobStep
        {
            Type = "Step",
            Status = JobStepStatus.Failed,
            StatusChanges = [new() { Status = JobStepStatus.Failed, ExceptionMessages = [message], ExceptionStackTrace = string.Empty }]
        };
        var sources = new ReplayWaitSources(
            () => Task.FromResult<IEnumerable<Job>>([]),
            "ScenarioReactor",
            () => Task.FromResult(new ReactorState("scenario-id", ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            "ScenarioReducer",
            () => Task.FromResult(new Reducers.ReducerState(ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            "ScenarioProjection",
            () => Task.FromResult(new Projections.ProjectionState(ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            GetJobSteps: _ => Task.FromResult<IEnumerable<JobStep>>([step]));

        try
        {
            await ReplayWaitDiagnostics.Run(() => throw new JobFailedWhileWaiting(job), sources);
        }
        catch (ReplayWaitDidNotComplete error)
        {
            return error;
        }

        throw new InvalidOperationException("The wait was expected to fail");
    }
}
