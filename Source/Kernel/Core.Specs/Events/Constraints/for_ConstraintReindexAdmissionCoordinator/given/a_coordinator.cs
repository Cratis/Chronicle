// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintReindexAdmissionCoordinator.given;

public class a_coordinator : Specification
{
    protected IJobsManager _jobsManager;
    private protected ConstraintReindexAdmissionCoordinator _coordinator;
    protected List<JobState> _jobs;
    protected List<IConstraintDefinition> _definitions;
    protected List<ReindexConstraintsRequest> _started;
    protected JobId _startedJob;
    protected bool _jobsCannotBeRead;
    protected int _definitionReads;

    void Establish()
    {
        _jobs = [];
        _definitions = [];
        _started = [];
        _startedJob = JobId.New();
        _jobsManager = Substitute.For<IJobsManager>();
        _jobsManager
            .Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Do<ReindexConstraintsRequest>(_started.Add))
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_startedJob)));
        _coordinator = new(
            EventSequenceId.Log,
            _jobsManager,
            () => Task.FromResult<Catch<IImmutableList<JobState>>>(_jobsCannotBeRead
                ? new InvalidOperationException("The jobs cannot be read")
                : _jobs.ToImmutableList()),
            () =>
            {
                _definitionReads++;
                return Task.FromResult<IEnumerable<IConstraintDefinition>>(_definitions);
            },
            NullLogger.Instance);
    }

    protected static UniqueConstraintDefinition Definition(string name, string property = "email") =>
        new(name, [new UniqueConstraintEventDefinition("SomeEvent", [property])]);

    protected static ConstraintDefinitionChange Change(IConstraintDefinition definition) =>
        new(definition.Name, true, [ConstraintChangeType.IndexedPropertiesChanged], ConstraintDefinitionComparison.ComputeRevision(definition));

    protected static ReindexConstraintsRequest RequestFor(params IConstraintDefinition[] definitions) =>
        new(EventSequenceId.Log, definitions.Select(Change).ToArray());

    protected JobState Job(JobStatus status, ReindexConstraintsRequest request)
    {
        var job = new JobState { Id = JobId.New(), Status = status, Request = request };
        _jobs.Add(job);
        return job;
    }

    protected IEnumerable<string> StartedNames => _started.SelectMany(_ => _.Changes).Select(_ => _.Name.Value);
}
