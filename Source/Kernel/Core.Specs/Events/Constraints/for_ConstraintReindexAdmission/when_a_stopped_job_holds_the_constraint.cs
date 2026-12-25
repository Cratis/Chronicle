// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;
using Orleans.Timers;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmission;

[PerFactSpecificationLifecycle]
public class when_a_stopped_job_holds_the_constraint : Specification
{
    static readonly UniqueConstraintDefinition _definition = new("A", [new UniqueConstraintEventDefinition("SomeEvent", ["email"])]);
    static readonly TimeSpan _short = TimeSpan.FromSeconds(5);
    static readonly TimeSpan _long = TimeSpan.FromMinutes(3);

    readonly List<TimeSpan> _intervals = [];
    readonly List<ReindexConstraintsRequest> _started = [];
    ConstraintReindexAdmission _admission;
    IGrainTimer _timer;
    Func<CancellationToken, Task> _tick;
    ReindexConstraintsRequest _request;
    ImmutableList<JobState> _jobs;

    async Task Establish()
    {
        _request = new(
            EventSequenceId.Log,
            [new(_definition.Name, true, [ConstraintChangeType.IndexedPropertiesChanged], ConstraintDefinitionComparison.ComputeRevision(_definition))]);
        _jobs = [new() { Id = JobId.New(), Status = JobStatus.Stopped, Request = Outdated() }];

        _timer = Substitute.For<IGrainTimer>();
        _timer.When(_ => _.Change(Arg.Any<TimeSpan>(), Arg.Any<TimeSpan>())).Do(call => _intervals.Add(call.ArgAt<TimeSpan>(1)));
        var timers = Substitute.For<ITimerRegistry>();
        timers.RegisterGrainTimer(
            Arg.Any<IGrainContext>(),
            Arg.Any<Func<Func<CancellationToken, Task>, CancellationToken, Task>>(),
            Arg.Any<Func<CancellationToken, Task>>(),
            Arg.Any<GrainTimerCreationOptions>()).Returns(call =>
            {
                _tick = call.Arg<Func<CancellationToken, Task>>();
                _intervals.Add(call.Arg<GrainTimerCreationOptions>().Period);
                return _timer;
            });

        var jobsManager = Substitute.For<IJobsManager>();
        jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Do<ReindexConstraintsRequest>(_started.Add))
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        var storage = Substitute.For<IStorage>();
        var eventStore = storage.GetEventStore("store");
        eventStore.GetNamespace("namespace").Jobs
            .GetJobs(Arg.Any<JobQuery>())
            .Returns(_ => Task.FromResult<Catch<IImmutableList<JobState>>>(_jobs));
        eventStore.Constraints.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>([_definition]));

        var silo = new TestKitSilo();
        silo.AddProbe(_ => jobsManager);
        silo.ServiceProvider.AddService(storage);
        silo.ServiceProvider.AddService<ILogger<ConstraintReindexAdmission>>(NullLogger<ConstraintReindexAdmission>.Instance);
        var runtime = Substitute.For<IGrainRuntime>();
        runtime.TimerRegistry.Returns(timers);
        runtime.GrainFactory.Returns(silo.GrainFactory);
        var creator = new TestGrainCreator(runtime, silo.ReminderRegistry, silo.ServiceProvider);
        var key = new EventSequenceKey(EventSequenceId.Log, "store", "namespace").ToString();
        _admission = (ConstraintReindexAdmission)creator.CreateGrainInstance<ConstraintReindexAdmission>(silo.GetOrAddGrainContext<ConstraintReindexAdmission>(IdSpan.Create(key)));
        await _admission.OnActivateAsync(CancellationToken.None);
        await _admission.Request(_request);
    }

    [Fact] void should_check_at_the_long_interval() => _intervals.ShouldContainOnly(_long);

    [Fact] async Task should_not_postpone_the_check_when_the_request_is_repeated()
    {
        await _admission.Request(_request);
        await _tick(CancellationToken.None);
        _intervals.ShouldContainOnly(_long);
    }

    [Fact] async Task should_return_to_the_short_interval_once_the_job_runs_again()
    {
        _jobs[0].Status = JobStatus.Running;
        await _tick(CancellationToken.None);
        _intervals[^1].ShouldEqual(_short);
    }

    [Fact] async Task should_start_the_waiting_rebuild_once_the_job_is_gone()
    {
        _jobs = [];
        await _tick(CancellationToken.None);
        _started.Count.ShouldEqual(1);
        _timer.Received(1).Dispose();
    }

    ReindexConstraintsRequest Outdated() => _request with { Changes = [_request.Changes.First() with { Revision = null }] };
}
