// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_refused_while_its_start_is_awaited;

/// <summary>
/// The job is not listed yet when the watchdog finds its preparation stranded, and asks for its scope while the watchdog reads
/// the configuration.
/// </summary>
public class and_the_refusal_arrives_while_the_watchdog_recovers : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly TaskCompletionSource<Observers> _configuration = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _listed;
    int _configurationReads;
    int _readsWhileHeld;
    bool _accepted;
    int _startedByTheRefusal;
    int _attempts;
    bool _nextJobRegistered;

    void Establish() => _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult<IImmutableList<JobState>>(
        _listed ? _started.Select(started => new JobState { Id = started.Job, Status = JobStatus.Running, Request = started.Request }).ToImmutableList() : []));

    void Because()
    {
        _starting = count => count == 1 ? Task.FromException(new StartFailed()) : Task.CompletedTask;
        try
        {
            _turns.Complete(CatchUp());
        }
        catch (StartFailed)
        {
            // The job was stamped and runs all the same.
        }

        _configurationProvider.GetFor(Arg.Any<string>()).Returns(_ => ++_configurationReads == 1 ? _configuration.Task : Task.FromResult(_observersConfig));
        var tick = _turns.Call(_observer.RunWatchdogAsync);
        _turns.RunUntilIdle();
        _readsWhileHeld = _configurationReads;
        _listed = true;

        // Another grant takes the claim from the job, so it is refused under the claim it was started with.
        _turns.Complete(_turns.Call(() => _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverCatchUp, 0UL)));
        _accepted = RegisterWithItsClaim(0);
        _startedByTheRefusal = _started.Count;
        _configuration.SetResult(_observersConfig);
        _turns.Complete(tick);
        _attempts = _observer.CatchupRecoveryAttempts;
        _nextJobRegistered = _started.Count > 1 && RegisterWithItsClaim(1);
    }

    [Fact] void should_have_the_watchdog_waiting_for_the_configuration() => _readsWhileHeld.ShouldEqual(1);
    [Fact] void should_refuse_the_registration() => _accepted.ShouldBeFalse();
    [Fact] void should_replace_the_refused_job() => _startedByTheRefusal.ShouldEqual(2);
    [Fact] void should_start_no_other_job() => _started.Count.ShouldEqual(2);
    [Fact] void should_not_count_an_attempt() => _attempts.ShouldEqual(0);
    [Fact] void should_let_the_new_job_register_its_scope() => _nextJobRegistered.ShouldBeTrue();

    sealed class StartFailed() : Exception("The job was started, but the call failed.");
}
