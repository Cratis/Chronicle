// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Admits the reindex jobs of one event sequence and remembers the work it has to defer.
/// </summary>
/// <param name="eventSequenceId">The <see cref="EventSequenceId"/> being reindexed.</param>
/// <param name="jobsManager">The <see cref="IJobsManager"/> of the namespace.</param>
/// <param name="getDefinitions">Reads the stored constraint definitions.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// Not thread safe; the owning grain serializes every call. Nothing is persisted: the first request after it is lost
/// finds the running jobs that no longer match the stored definitions, and so does the end of such a job.
/// </remarks>
internal class ConstraintReindexAdmissionCoordinator(
    EventSequenceId eventSequenceId,
    IJobsManager jobsManager,
    Func<Task<IEnumerable<IConstraintDefinition>>> getDefinitions,
    ILogger logger)
{
    readonly Dictionary<ConstraintName, ConstraintDefinitionChange> _pending = [];
    readonly Dictionary<JobId, ReindexConstraintsRequest> _awaited = [];
    readonly HashSet<JobId> _ended = [];
    bool _recovered;

    /// <summary>
    /// Gets a value indicating whether there is work that depends on a later call to <see cref="Poll"/>.
    /// </summary>
    public bool HasPending => _pending.Count > 0 || _awaited.Count > 0;

    /// <summary>
    /// Request a reindex.
    /// </summary>
    /// <param name="request">The <see cref="ReindexConstraintsRequest"/>.</param>
    /// <returns>The started, reused or blocking job identifier, or the reason admission was refused.</returns>
    public async Task<Result<JobId, string>> Request(ReindexConstraintsRequest request)
    {
        var jobs = await GetOutstandingJobs();
        await Recover(jobs);
        return await Admit(request, jobs, false);
    }

    /// <summary>
    /// Record that a job has ended and start what it leaves to be rebuilt.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the ended job.</param>
    /// <param name="request">The request of the ended job.</param>
    /// <returns>Awaitable task.</returns>
    public Task JobEnded(JobId jobId, ReindexConstraintsRequest request)
    {
        _ended.Add(jobId);
        _awaited[jobId] = request;
        return Poll();
    }

    /// <summary>
    /// Start the work left by jobs that have ended or are gone. Failures are logged and retried by the next call.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task Poll()
    {
        try
        {
            var jobs = await GetOutstandingJobs();
            var gone = _awaited.Keys.Where(id => _ended.Contains(id) || jobs.All(_ => _.Id != id)).ToArray();
            foreach (var jobId in gone)
            {
                await FollowUp(_awaited[jobId]);
                _awaited.Remove(jobId);
            }

            if (gone.Length == 0 && _pending.Count > 0)
            {
                await FollowUp(null);
            }
        }
        catch (Exception ex)
        {
            logger.FailedStartingDeferredReindex(eventSequenceId, ex);
        }
    }

    async Task Recover(IEnumerable<JobState> jobs)
    {
        if (_recovered)
        {
            return;
        }

        var definitions = await getDefinitions();
        foreach (var job in jobs)
        {
            if (job.Request is ReindexConstraintsRequest held &&
                held.EventSequenceId == eventSequenceId &&
                ConstraintReindexAdmissionDecision.FollowUpFor(eventSequenceId, held, definitions, []).Count > 0)
            {
                _awaited[job.Id] = held;
            }
        }

        _recovered = true;
    }

    async Task FollowUp(ReindexConstraintsRequest? ended)
    {
        var changes = ConstraintReindexAdmissionDecision.FollowUpFor(eventSequenceId, ended, await getDefinitions(), _pending.Values);

        // Everything stays pending until it is admitted, so a failure here loses nothing.
        _pending.Clear();
        foreach (var change in changes)
        {
            _pending[change.Name] = change;
        }

        if (changes.Count == 0)
        {
            return;
        }

        var result = await Admit(new(eventSequenceId, changes), await GetOutstandingJobs(), true);
        if (result.TryGetError(out var error))
        {
            logger.DeferredReindexNotAdmitted(eventSequenceId, error);
        }
    }

    async Task<Result<JobId, string>> Admit(ReindexConstraintsRequest request, IReadOnlyCollection<JobState> jobs, bool isFollowUp)
    {
        var outcome = ConstraintReindexAdmissionDecision.ForRequest(request, jobs.Where(_ => !_ended.Contains(_.Id)));
        // What is deferred or not yet started stays pending, and so does a refused follow-up: it has no caller to retry it.
        var stillOwed = outcome.ToStart
            .Concat(outcome.Deferred.Select(_ => _.Change))
            .Concat(isFollowUp ? outcome.Refused.Select(_ => _.Change) : [])
            .Select(_ => _.Name)
            .ToHashSet();
        foreach (var change in request.Changes.Where(_ => !stillOwed.Contains(_.Name)))
        {
            _pending.Remove(change.Name);
        }

        foreach (var (change, blocker) in outcome.Deferred)
        {
            _pending[change.Name] = change;
            _awaited[blocker.Id] = (ReindexConstraintsRequest)blocker.Request;
        }

        JobId? startedJob = null;
        if (outcome.ToStart.Count > 0 || request.Changes.Count == 0)
        {
            var started = await jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(request with { Changes = outcome.ToStart });
            if (!started.TryGetResult(out var jobId))
            {
                return Result<JobId, string>.Failed(started.Match(_ => string.Empty, error => error.ToString()));
            }

            startedJob = jobId;
            outcome.ToStart.ForEach(_ => _pending.Remove(_.Name));
        }

        if (outcome.Refused.Count > 0)
        {
            var blocker = outcome.Refused[0].Blocker;
            return Result<JobId, string>.Failed($"Covering reindex job '{blocker.Id}' has status {blocker.Status}");
        }

        return startedJob ?? (outcome.Reused.Count > 0 ? outcome.Reused[0] : outcome.Deferred[0].Blocker.Id);
    }

    async Task<IReadOnlyCollection<JobState>> GetOutstandingJobs()
    {
        var jobs = await jobsManager.GetOutstandingJobsOf<IReindexConstraints>();

        // A job that has left the list can be resumed later and must then count as active again.
        _ended.RemoveWhere(id => !_awaited.ContainsKey(id) && jobs.All(_ => _.Id != id));
        return jobs;
    }
}
