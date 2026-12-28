// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage;

using context = Cratis.Chronicle.Kernel.Integration.for_DormantObserver.when_waking_to_a_stopped_catch_up.and_the_gap_is_too_large_to_resume_from_the_cursor.context;
using KernelEventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using KernelNamespaceName = Cratis.Chronicle.Concepts.EventStoreNamespaceName;

namespace Cratis.Chronicle.Kernel.Integration.for_DormantObserver.when_waking_to_a_stopped_catch_up;

/// <summary>
/// A dormant observer wakes to more events than it resumes from its cursor, and a catch-up of it was left stopped (#7043). The
/// stopped job asks the observer whether it is subscribed before it resumes. The observer must be able to answer, so it can not
/// be waiting for the job while it is still activating: that is only broken by the response timeout of the call.
/// </summary>
/// <remarks>
/// The stopped job is seeded in storage; it was not started and stopped by a kernel. The safety net is set far beyond what the
/// specification can take and nothing is appended after the gap, so neither can be what delivers the events.
/// </remarks>
/// <param name="context">The specification context.</param>
[Collection(given.DormantCatchUpCollection.Name)]
public class and_the_gap_is_too_large_to_resume_from_the_cursor(context context) : Given<context>(context)
{
    public class context(given.DormantCatchUpFixture fixture) : given.a_dormant_reactor<given.DormantCatchUpFixture>(fixture)
    {
        public static readonly TimeSpan LongestAcceptableResume = TimeSpan.FromSeconds(10);

        public IReadOnlyList<TimeSpan> Resumes;
        public EventSequenceNumber[] Appended;
        public EventSequenceNumber[] HandledAfterTheWake;
        public IReadOnlyList<string> FailedCalls;

        JobId _stoppedJob;

        protected override void ConfigureObserverSettings(Dictionary<string, string?> settings)
        {
            settings["Observers:DormantResumeMaxEvents"] = "1";
            settings["Observers:DormantSafetyNet"] = "7200";
        }

        protected override void ConfigureSiloServices(IServiceCollection services)
        {
            services.AddSingleton<IIncomingGrainCallFilter>(ChronicleFixture.Resumes);
            services.AddSingleton<IOutgoingGrainCallFilter>(ChronicleFixture.Failures);
        }

        async Task Establish()
        {
            await _store.EventLog.Append("source", new given.DormantObserverEvent("first"));
            await WaitForHandled(1);
            await WaitUntilReleased();
            await WaitUntilNoneIsResident([_handler]);
            _stoppedJob = await LeaveStoppedCatchUp();
        }

        async Task Because()
        {
            Reactor.Reset();
            ChronicleFixture.Failures.Reset();
            var result = await _store.EventLog.AppendMany(
                "source",
                [.. Enumerable.Range(0, 5).Select(number => new given.DormantObserverEvent($"gap {number}"))]);
            Appended = [.. result.SequenceNumbers];

            // Longer than the response timeout that breaks a wait of the observer for itself, so such a wait is measured and not guessed.
            Resumes = await ReadinessWait.Until(() => Task.FromResult(ChronicleFixture.Resumes.For(_stoppedJob)), resumes => resumes.Count > 0, TimeSpan.FromSeconds(120));
            try
            {
                await ReadinessWait.Until(() => Task.FromResult(Reactor.Handled.Count), handled => handled >= Appended.Length, TimeSpan.FromSeconds(120));
            }
            catch (TimeoutException)
            {
                // What was handled is asserted on, so events left behind and a slow resume are reported as the two failures they are.
            }

            // Task.Delay: time-behavior; observe a quiet window to detect duplicate deliveries after waking.
            await Task.Delay(TimeSpan.FromSeconds(2));
            HandledAfterTheWake = [.. Reactor.Handled];
            FailedCalls = ChronicleFixture.Failures.All;
        }

        async Task<JobId> LeaveStoppedCatchUp()
        {
            var eventStore = Services.GetRequiredService<IStorage>().GetEventStore(_store.Name.Value);
            var definition = await eventStore.Observers.Get(_handler.Id.Value);
            var jobId = JobId.New();
            var now = DateTimeOffset.UtcNow;
            var saved = await eventStore.GetNamespace(KernelNamespaceName.Default).Jobs.Save(
                jobId,
                new JobStateWithLastHandledEvent
                {
                    Id = jobId,
                    Type = typeof(CatchUpObserver),
                    Status = JobStatus.Stopped,
                    StopFinalized = true,
                    Created = now,
                    StatusChanges = [new() { Status = JobStatus.StartingSteps, Occurred = now }, new() { Status = JobStatus.Stopped, Occurred = now }],
                    Progress = new() { TotalSteps = 1, StoppedSteps = 1 },
                    Request = new CatchUpObserverRequest(
                        new ObserverKey(_handler.Id.Value, _store.Name.Value, KernelNamespaceName.Default, KernelEventSequenceId.Log),
                        ObserverType.Reactor,
                        Concepts.Events.EventSequenceNumber.First,
                        definition.EventTypes)
                });
            saved.IsSuccess.ShouldBeTrue();
            return jobId;
        }
    }

    [Fact] void should_answer_the_resume_without_waiting_for_the_activation() => Context.Resumes[0].ShouldBeLessThan(context.LongestAcceptableResume);
    [Fact] void should_not_fail_any_call_to_the_observer_or_the_job() => Context.FailedCalls.ShouldBeEmpty();
    [Fact] void should_handle_every_event_once_and_in_order() => Context.HandledAfterTheWake.ShouldEqual(Context.Appended);
}
