// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Admits the reindex jobs of one event sequence and remembers the work it has to defer.
/// </summary>
/// <param name="eventSequenceId">The <see cref="EventSequenceId"/> being reindexed.</param>
/// <param name="jobsManager">The <see cref="IJobsManager"/> of the namespace.</param>
/// <param name="getOutstandingJobs">Reads the outstanding reindex jobs, or the reason they could not be read.</param>
/// <param name="getDefinitions">Reads the stored constraint definitions.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// Not thread safe; the owning grain serializes every call. Nothing is persisted: the first request after it is lost
/// finds the running jobs that no longer match the stored definitions, and so does the end of such a job.
/// </remarks>
internal class ConstraintReindexAdmissionCoordinator(
    EventSequenceId eventSequenceId,
    IJobsManager jobsManager,
    Func<Task<Catch<IImmutableList<JobState>>>> getOutstandingJobs,
    Func<Task<IEnumerable<IConstraintDefinition>>> getDefinitions,
    ILogger logger)
{
    readonly Dictionary<ConstraintName, ConstraintDefinitionChange> _pending = [];
    readonly Dictionary<JobId, ReindexConstraintsRequest> _awaited = [];
    readonly HashSet<JobId> _ended = [];

    /// <summary>
    /// The jobs whose index may not match the current definition.
    /// </summary>
    /// <remarks>
    /// A job reads the definition when its step runs, so one that was running while another revision was requested may
    /// have indexed that one, even when the definition has gone back to what the job was asked for.
    /// </remarks>
    readonly HashSet<(JobId Job, ConstraintName Name)> _uncertain = [];

    /// <summary>
    /// Requested while the running jobs could not be read, so the jobs that hold them are not known yet.
    /// </summary>
    readonly HashSet<ConstraintName> _requestedWithoutKnowingJobs = [];

    /// <summary>
    /// The outstanding jobs as last read, or null when they could not be read.
    /// </summary>
    IReadOnlyCollection<JobState>? _lastKnownJobs;
    string? _reportedRefusal;
    bool _recovered;

    /// <summary>
    /// Gets a value indicating whether there is work that depends on a later call to <see cref="Poll"/>.
    /// </summary>
    public bool HasPending => _pending.Count > 0 || _awaited.Count > 0;

    /// <summary>
    /// Gets a value indicating whether nothing pending can start before someone resumes or removes a job.
    /// </summary>
    /// <remarks>
    /// False when the jobs could not be read, and when a job could not be started, since both can work the next time.
    /// </remarks>
    public bool IsWaitingOnlyForJobsThatCannotFinish
    {
        get
        {
            if (_lastKnownJobs is null)
            {
                return false;
            }

            var jobs = _lastKnownJobs.Where(_ => !_ended.Contains(_.Id)).ToArray();
            return _awaited.Keys.All(id => Array.Exists(jobs, job => job.Id == id && !ConstraintReindexAdmissionDecision.CanFinishReindex(job.Status))) &&
                _pending.Keys.All(name => ConstraintReindexAdmissionDecision.IsHeldOnlyByJobsThatCannotFinish(eventSequenceId, name, jobs));
        }
    }

    /// <summary>
    /// Request a reindex.
    /// </summary>
    /// <param name="request">The <see cref="ReindexConstraintsRequest"/>.</param>
    /// <returns>The started, reused or blocking job identifier, or the reason admission was refused.</returns>
    public async Task<Result<JobId, string>> Request(ReindexConstraintsRequest request)
    {
        var result = await Admit(request);
        if (result.TryGetError(out var error))
        {
            return Result<JobId, string>.Failed(error);
        }

        var admitted = result.AsT0;
        return admitted.Refusal is null ? admitted.JobId! : Result<JobId, string>.Failed(admitted.Refusal);
    }

    /// <summary>
    /// Request a reindex and tell which constraints are only waiting for one.
    /// </summary>
    /// <param name="request">The <see cref="ReindexConstraintsRequest"/>.</param>
    /// <returns>What became of the constraints, or the reason none of them could be admitted.</returns>
    public async Task<Result<ConstraintReindexAdmitted, string>> Admit(ReindexConstraintsRequest request)
    {
        // Remembered before anything can fail: a registration is only asked for once, so nobody repeats the request.
        foreach (var change in request.Changes)
        {
            _pending[change.Name] = change;
        }

        _lastKnownJobs = null;
        var lookup = await getOutstandingJobs();
        if (lookup.TryGetException(out var exception))
        {
            // Unknown is not the same as none: starting now could rebuild a constraint in two jobs at once.
            logger.FailedReadingOutstandingReindexes(eventSequenceId, exception);
            _requestedWithoutKnowingJobs.UnionWith(request.Changes.Select(_ => _.Name));
            return Result<ConstraintReindexAdmitted, string>.Failed("The outstanding reindex jobs could not be read. The reindex is tried again.");
        }

        var jobs = Known(lookup.AsT0);
        foreach (var change in request.Changes)
        {
            MarkUncertain(jobs, change.Name, held => held.Revision != change.Revision);
        }

        await Recover(jobs);
        return await Admit(request, jobs);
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

    static string RefusalBy(JobState blocker) =>
        $"Covering reindex job '{blocker.Id}' has status {blocker.Status}. The reindex is tried again when that job no longer holds the constraint.";

    async Task Recover(IEnumerable<JobState> jobs)
    {
        if (_recovered)
        {
            return;
        }

        var held = jobs
            .Where(job => job.Request is ReindexConstraintsRequest request && request.EventSequenceId == eventSequenceId)
            .ToDictionary(job => job.Id, job => (ReindexConstraintsRequest)job.Request);
        if (held.Count > 0)
        {
            var definitions = await getDefinitions();
            foreach (var (jobId, request) in held.Where(job => ConstraintReindexAdmissionDecision.FollowUpFor(eventSequenceId, job.Value, definitions, []).Count > 0))
            {
                _awaited[jobId] = request;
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
            _reportedRefusal = null;
            return;
        }

        var result = await Admit(new(eventSequenceId, changes), await GetOutstandingJobs());
        var error = result.TryGetError(out var failure) ? failure : result.AsT0.Refusal;
        if (error is not null && error != _reportedRefusal)
        {
            logger.DeferredReindexNotAdmitted(eventSequenceId, error);
        }

        // A stopped job can hold a constraint for days, and this is tried again on every poll.
        _reportedRefusal = error;
    }

    async Task<Result<ConstraintReindexAdmitted, string>> Admit(ReindexConstraintsRequest request, IReadOnlyCollection<JobState> jobs)
    {
        var outcome = ConstraintReindexAdmissionDecision.ForRequest(request, jobs.Where(_ => !_ended.Contains(_.Id)), (job, name) => _uncertain.Contains((job, name)));

        // Only a reused job settles a change here. A refused one stays pending: a registration has no caller to repeat it.
        var stillOwed = outcome.ToStart
            .Concat(outcome.Deferred.Select(_ => _.Change))
            .Concat(outcome.Refused.Select(_ => _.Change))
            .Select(_ => _.Name)
            .ToHashSet();
        foreach (var change in request.Changes.Where(_ => !stillOwed.Contains(_.Name)))
        {
            _pending.Remove(change.Name);
        }

        foreach (var (change, blocker) in outcome.Deferred)
        {
            _pending[change.Name] = change;
            _uncertain.Add((blocker.Id, change.Name));
            _awaited[blocker.Id] = (ReindexConstraintsRequest)blocker.Request;
        }

        JobId? startedJob = null;
        if (outcome.ToStart.Count > 0 || request.Changes.Count == 0)
        {
            var started = await jobsManager.Start<IReindexConstraints, ReindexConstraintsRequest>(request with { Changes = outcome.ToStart });
            if (!started.TryGetResult(out var jobId))
            {
                var reason = started.Match(_ => string.Empty, error => $"{error}.");
                return Result<ConstraintReindexAdmitted, string>.Failed(outcome.ToStart.Count > 0 ? $"{reason} The reindex is tried again." : reason);
            }

            startedJob = jobId;
            outcome.ToStart.ForEach(_ => _pending.Remove(_.Name));
        }

        // One constraint that has to wait must not make the others look unadmitted: their jobs are stored, and asking again
        // after those jobs have ended would rebuild them once more. A reused job is no guarantee: it can have read another
        // definition that was stored meanwhile, which is remembered in memory only, or be removed before it has run. Whoever
        // asks again once it has ended gets a job of its own.
        var waiting = outcome.Reused
            .Select(_ => new ConstraintReindexWaiting(_.Change.Name, $"Reindex job '{_.Job.Id}' was started earlier and may have read another definition."))
            .Concat(outcome.Deferred.Select(_ => new ConstraintReindexWaiting(_.Change.Name, $"Reindex job '{_.Blocker.Id}' is rebuilding an earlier definition.")))
            .Concat(outcome.Refused.Select(_ => new ConstraintReindexWaiting(_.Change.Name, RefusalBy(_.Blocker))))
            .ToArray();
        var rebuiltBy = outcome.Reused.ConvertAll(_ => new ConstraintReindexJob(_.Change.Name, _.Job.Id));
        if (startedJob is not null)
        {
            rebuiltBy.AddRange(outcome.ToStart.Select(_ => new ConstraintReindexJob(_.Name, startedJob)));
        }

        return new ConstraintReindexAdmitted(
            startedJob ?? outcome.Reused.Select(_ => _.Job.Id).Concat(outcome.Deferred.Select(_ => _.Blocker.Id)).FirstOrDefault(),
            waiting,
            rebuiltBy,
            outcome.Refused.Select(_ => RefusalBy(_.Blocker)).FirstOrDefault());
    }

    async Task<IReadOnlyCollection<JobState>> GetOutstandingJobs()
    {
        _lastKnownJobs = null;
        var lookup = await getOutstandingJobs();
        return lookup.TryGetException(out var exception) ? throw exception : Known(lookup.AsT0);
    }

    IReadOnlyCollection<JobState> Known(IReadOnlyCollection<JobState> jobs)
    {
        foreach (var name in _requestedWithoutKnowingJobs)
        {
            MarkUncertain(jobs, name, _ => true);
        }

        _requestedWithoutKnowingJobs.Clear();

        // A job that has left the list can be resumed later and must then count as active again.
        _ended.RemoveWhere(id => !_awaited.ContainsKey(id) && jobs.All(_ => _.Id != id));
        _uncertain.RemoveWhere(_ => !_awaited.ContainsKey(_.Job) && jobs.All(job => job.Id != _.Job));
        _lastKnownJobs = jobs;
        return jobs;
    }

    void MarkUncertain(IEnumerable<JobState> jobs, ConstraintName name, Func<ConstraintDefinitionChange, bool> mayDiffer)
    {
        foreach (var job in jobs)
        {
            if (job.Request is ReindexConstraintsRequest held &&
                held.EventSequenceId == eventSequenceId &&
                held.Changes.Any(change => change.Name == name && mayDiffer(change)))
            {
                _uncertain.Add((job.Id, name));
            }
        }
    }
}
