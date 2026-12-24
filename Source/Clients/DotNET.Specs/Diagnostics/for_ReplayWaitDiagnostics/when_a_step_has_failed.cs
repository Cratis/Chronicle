// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Diagnostics.for_ReplayWaitDiagnostics;

public class when_a_step_has_failed : Specification
{
    const string RedactedText = "SampleOnly";
    const string StackFrame = "   at SampleOnlyComponent.Read() in /sample/SampleOnly.cs:line 1";

    readonly Job _job = new(Substitute.For<IEventStore>()) { Id = Guid.NewGuid(), Type = "ReplayObserverPartition", Status = JobStatus.CompletedWithFailures };
    readonly Job _otherJob = new(Substitute.For<IEventStore>()) { Id = Guid.NewGuid(), Type = "ReplayObserverPartition", Status = JobStatus.Failed };
    ReplayWaitDidNotComplete? _error;

    async Task Because()
    {
        JobStep[] primarySteps =
        [
            Step("WithStack", [$"{RedactedText} message"], $"Example.{RedactedText}Exception: example message\n{StackFrame}"),
            Step("StackOnly", [], StackFrame)
        ];
        JobStep[] otherSteps =
        [
            Step("KnownFailure", ["Subscriber is disconnected"], string.Empty),
            Step("UnknownFailure", UnrecognizedMessages(), string.Empty)
        ];
        var sources = new ReplayWaitSources(
            () => Task.FromResult<IEnumerable<Job>>([_otherJob]),
            "ScenarioReactor",
            () => Task.FromResult(new ReactorState("scenario-id", ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            "ScenarioReducer",
            () => Task.FromResult(new Reducers.ReducerState(ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            "ScenarioProjection",
            () => Task.FromResult(new Projections.ProjectionState(ObserverRunningState.Active, true, 1UL, 2UL, 3UL)),
            GetJobSteps: job => Task.FromResult<IEnumerable<JobStep>>(job.Id == _job.Id ? primarySteps : otherSteps));

        try
        {
            await ReplayWaitDiagnostics.Run(() => throw new JobFailedWhileWaiting(_job), sources);
        }
        catch (ReplayWaitDidNotComplete error)
        {
            _error = error;
        }
    }

    static JobStep Step(string type, IEnumerable<string> messages, string stackTrace) => new()
    {
        Type = type,
        Status = JobStepStatus.Failed,
        StatusChanges = [new() { Status = JobStepStatus.Failed, ExceptionMessages = messages, ExceptionStackTrace = stackTrace }]
    };

    static IEnumerable<string> UnrecognizedMessages()
    {
        yield return $"{RedactedText} note";
        yield return "subscriber is disconnected";
        yield return "Subscriber is disconnected ";
        yield return "Subscriber is disconnected: sample context";
        throw new InvalidOperationException("Only the first four messages may be read");
    }

    [Theory]
    [InlineData("WithStack", "unrecognized message")]
    [InlineData("StackOnly", "no message")]
    void should_show_only_a_fixed_failure_description_when_there_is_a_stack(string stepType, string reason) =>
        _error!.Message.ShouldContain($"type={stepType} status=Failed failure details unavailable ({reason})");

    [Fact] void should_classify_an_exact_allowlisted_message_without_a_stack() => _error!.Message.ShouldContain("type=KnownFailure status=Failed failure: subscriber disconnected");
    [Fact] void should_ignore_near_matches_and_not_read_past_the_message_cap() => _error!.Message.ShouldContain("type=UnknownFailure status=Failed failure details unavailable");
    [Fact] void should_not_print_raw_messages_types_methods_or_paths() => _error!.Message.ShouldNotContain(RedactedText);
}
