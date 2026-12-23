// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Diagnostics.for_ReplayWaitDiagnostics;

public class when_a_step_has_failed : Specification
{
    readonly Job _job = new(Substitute.For<IEventStore>()) { Id = Guid.NewGuid(), Type = "ReplayObserverPartition", Status = JobStatus.CompletedWithFailures };
    ReplayWaitDidNotComplete? _error;

    async Task Because()
    {
        var sources = new ReplayWaitSources(
            () => Task.FromResult<IEnumerable<Job>>([]),
            "ScenarioReactor",
            () => Task.FromResult(new ReactorState("scenario-id", ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            "ScenarioReducer",
            () => Task.FromResult(new Reducers.ReducerState(ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            "ScenarioProjection",
            () => Task.FromResult(new Projections.ProjectionState(ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            GetJobSteps: _ => Task.FromResult<IEnumerable<JobStep>>(
            [
                Step(
                    ["confidential-message"],
                    "System.InvalidOperationException: confidential-header\n   at Some.Subscriber.OnNext(String value) in /confidential-path/Subscriber.cs:line 1\n   at Some.Step.Perform()"),
                Step(["Subscriber is disconnected"], string.Empty)
            ]));

        try
        {
            await ReplayWaitDiagnostics.Run(() => throw new JobFailedWhileWaiting(_job), sources);
        }
        catch (ReplayWaitDidNotComplete error)
        {
            _error = error;
        }
    }

    static JobStep Step(IEnumerable<string> messages, string stackTrace) => new()
    {
        Status = JobStepStatus.Failed,
        StatusChanges = [new() { Status = JobStepStatus.Failed, ExceptionMessages = messages, ExceptionStackTrace = stackTrace }]
    };

    [Fact] void should_show_the_exception_type_and_method_names() => _error!.Message.ShouldContain("exception=System.InvalidOperationException frames=[Some.Subscriber.OnNext <- Some.Step.Perform]");
    [Fact] void should_classify_a_failure_without_an_exception() => _error!.Message.ShouldContain("no exception recorded (subscriber disconnected)");
    [Fact] void should_not_print_messages_or_paths() => _error!.Message.ShouldNotContain("confidential");
}
