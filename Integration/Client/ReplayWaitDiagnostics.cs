// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reducers;
using ProjectionState = Cratis.Chronicle.Projections.ProjectionState;

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// Adds a bounded, best effort snapshot of jobs and observers to a replay wait failure, without changing the wait.
/// </summary>
internal static partial class ReplayWaitDiagnostics
{
    internal const int MaxJobs = 20;
    internal const int MaxIdentifierLength = 128;
    internal const int MaxSectionLength = 2048;
    internal const int MaxSummaryLength = 8192;

    const string TruncatedMarker = "...[truncated]";

    /// <summary>
    /// Runs the wait once; on cancellation, timeout or terminal job failure, throws <see cref="ReplayWaitDidNotComplete"/> with a bounded snapshot.
    /// </summary>
    /// <param name="wait">The original wait.</param>
    /// <param name="sources">Where to read the snapshot from.</param>
    /// <param name="createBudget">Optional factory of the single shared budget for the snapshot reads; defaults to five seconds.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="ReplayWaitDidNotComplete">The wait did not finish successfully; the original exception is the inner exception.</exception>
    public static async Task Run(Func<Task> wait, ReplayWaitSources sources, Func<CancellationTokenSource>? createBudget = null)
    {
        try
        {
            await wait();
        }
        catch (Exception original) when (original is OperationCanceledException or TimeoutException or JobFailedWhileWaiting)
        {
            var failed = (original as JobFailedWhileWaiting)?.Job;
            throw new ReplayWaitDidNotComplete(await TakeSnapshot(sources, failed, createBudget ?? DefaultBudget), original);
        }
    }

    static CancellationTokenSource DefaultBudget() => new(TimeSpan.FromSeconds(5));

    static async Task<string> TakeSnapshot(ReplayWaitSources sources, Job? failed, Func<CancellationTokenSource> createBudget)
    {
        try
        {
            using var budget = createBudget();
            var token = budget.Token;
            var sections = await Task.WhenAll(
                DescribeJobs(sources, failed, token),
                Read(async () => DescribeObserver("reactor", sources.ReactorName, await sources.GetReactorState()), token),
                Read(async () => DescribeObserver("reducer", sources.ReducerName, await sources.GetReducerState()), token),
                Read(async () => DescribeObserver("projection", sources.ProjectionName, await sources.GetProjectionState()), token));
            var context = sources.ScenarioSource is { } source ? $"scenario context: source={Sanitize(source)}" : null;
            var summary = context is null ? sections : sections.Take(1).Append(context).Concat(sections.Skip(1));
            return Cap(string.Join(Environment.NewLine, summary.Select(_ => Cap(_, MaxSectionLength))), MaxSummaryLength);
        }
        catch (Exception exception)
        {
            return $"snapshot failed: {exception.GetType().Name}";
        }
    }

    static Task<string> Read(Func<Task<string>> reader, CancellationToken budget) => Read(reader, failure => failure, budget);

    static async Task<T> Read<T>(Func<Task<T>> reader, Func<string, T> onFailure, CancellationToken budget)
    {
        try
        {
            var read = reader();
            _ = read.ContinueWith(static task => task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return await read.WaitAsync(budget);
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            return onFailure("snapshot timed out");
        }
        catch (Exception exception)
        {
            return onFailure($"snapshot failed: {exception.GetType().Name}");
        }
    }

    static async Task<string> DescribeJobs(ReplayWaitSources sources, Job? failed, CancellationToken budget)
    {
        var primary = failed is null ? Task.FromResult<string?>(null) : DescribePrimary();
        var others = DescribePolledJobs(failed?.Id, sources, budget);
        var first = await primary;
        var rest = await others;
        return first is null ? rest : $"jobs: (failure poll){Environment.NewLine}{first}{Environment.NewLine}{rest}";

        async Task<string?> DescribePrimary() => await DescribeJob(failed!, sources, budget);
    }

    static async Task<string> DescribePolledJobs(JobId? excluded, ReplayWaitSources sources, CancellationToken budget)
    {
        var limit = excluded is null ? MaxJobs : MaxJobs - 1;
        var (shown, error) = await Read(
            async () => (Jobs: (await sources.GetJobs()).Where(_ => _.Id != excluded).OrderByDescending(IsFailed).Take(limit + 1).ToArray(), Error: (string?)null),
            failure => ([], failure),
            budget);
        if (error is not null) return $"jobs: {error}";
        if (shown.Length == 0)
        {
            return "jobs: none outstanding";
        }

        var entries = await Task.WhenAll(shown.Take(limit).Select(job => DescribeJob(job, sources, budget)));
        var rows = entries.Prepend("jobs:");
        if (shown.Length > limit)
        {
            rows = rows.Append($"  more jobs omitted {TruncatedMarker}");
        }

        return string.Join(Environment.NewLine, rows);
    }

    static async Task<string> DescribeJob(Job job, ReplayWaitSources sources, CancellationToken budget)
    {
        var progress = job.Progress;
        var row = $"  job {job.Id.Value:D} type={Sanitize(job.Type.Value)} status={job.Status} steps total={progress.TotalSteps} successful={progress.SuccessfulSteps} failed={progress.FailedSteps} stopped={progress.StoppedSteps} isCompleted={progress.IsCompleted} isStopped={progress.IsStopped}";
        if (!IsFailed(job)) return row;

        var scope = Read(
            async () => sources.GetJobScope is { } lookup && await lookup(job.Id) is { } owner
                ? $"observer={Sanitize(owner.Observer)} partition={Sanitize(owner.Partition)}"
                : "unavailable",
            budget);
        var steps = Read(async () => DescribeSteps(await (sources.GetJobSteps?.Invoke(job) ?? job.GetJobSteps())), budget);
        return $"{row}{Environment.NewLine}    job scope {await scope}{Environment.NewLine}    job steps: {await steps}";
    }

    static bool IsFailed(Job job) => job.Status is JobStatus.Failed or JobStatus.CompletedWithFailures;

    static string DescribeSteps(IEnumerable<JobStep> steps)
    {
        const int maxSteps = 3;
        var shown = steps.OrderByDescending(_ => IsFailedStep(_.Status)).Take(maxSteps + 1).ToArray();
        if (shown.Length == 0) return "none available";

        var rows = shown.Take(maxSteps).Select(DescribeStep);
        if (shown.Length > maxSteps) rows = rows.Append($"more steps omitted {TruncatedMarker}");
        return string.Join(Environment.NewLine + "    ", rows);
    }

    static string DescribeStep(JobStep step)
    {
        const int maxChanges = 4;
        var ordered = step.StatusChanges.OrderBy(_ => _.Occurred).ToArray();
        var latest = ordered.TakeLast(maxChanges - 1).ToList();
        var terminal = ordered.LastOrDefault(_ => IsFailedStep(_.Status) || _.Status is JobStepStatus.CompletedSuccessfully or JobStepStatus.Stopped);
        var extra = terminal is not null && !latest.Contains(terminal) ? terminal : ordered.SkipLast(latest.Count).LastOrDefault();
        if (extra is not null) latest.Add(extra);

        var history = latest.OrderBy(_ => _.Occurred).Select(_ => $"{_.Occurred:O} {_.Status}");
        var marker = ordered.Length > latest.Count ? $" {TruncatedMarker}" : string.Empty;
        var failure = ordered.LastOrDefault(_ => IsFailedStep(_.Status)) is { } failed ? $" {DescribeFailure(failed)}" : string.Empty;
        return $"step {step.Id.Value:D} type={Sanitize(step.Type.Value)} status={step.Status}{failure} history{marker}=[{string.Join(", ", history)}]";
    }

    /// <summary>
    /// Describes a failed step transition. Exception messages can carry event content and are never printed; only type and
    /// method names and a fixed classification are.
    /// </summary>
    /// <param name="failure">The failed transition.</param>
    /// <returns>Safe diagnostic evidence for the failure.</returns>
    static string DescribeFailure(JobStepStatusChanged failure)
    {
        const int maxFrames = 3;
        var lines = (failure.ExceptionStackTrace ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var type = lines.Length > 0 ? ExceptionTypeHeader.Match(lines[0]) : Match.Empty;
        var frames = lines
            .Select(_ => StackFrame.Match(_))
            .Where(_ => _.Success)
            .Take(maxFrames)
            .Select(_ => Sanitize(_.Groups["method"].Value))
            .ToArray();

        if (!type.Success && frames.Length == 0)
        {
            var classification = (failure.ExceptionMessages ?? []).Select(Classify).FirstOrDefault(_ => _ is not null);
            return classification is null ? "no exception recorded" : $"no exception recorded ({classification})";
        }

        var exception = type.Success ? Sanitize(type.Groups["type"].Value) : "unknown";
        return $"exception={exception} frames=[{string.Join(" <- ", frames)}]";
    }

    /// <summary>
    /// Classifies the fixed messages the kernel's observer job steps fail with without an exception.
    /// </summary>
    /// <param name="message">A message from the failed transition.</param>
    /// <returns>The allowlisted classification, or null for any other message.</returns>
    static string? Classify(string message) => message switch
    {
        "Subscriber is disconnected" => "subscriber disconnected",
        "The prepared job step state was missing its observer key" => "missing observer key",
        "One or more partitions failed and are parked for recovery" => "partitions parked for recovery",
        _ => null
    };

    [GeneratedRegex(@"^\s*(?<type>(?:[A-Za-z_]\w*\.)+\w*Exception)(?=:|\s*$)", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex ExceptionTypeHeader { get; }

    [GeneratedRegex(@"^\s*at (?<method>[\w.`<>+\[\],|]+)\(", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex StackFrame { get; }

    static bool IsFailedStep(JobStepStatus status) => status is JobStepStatus.Failed or JobStepStatus.CompletedWithFailure;

    static string DescribeObserver(string role, string name, ReactorState state) =>
        Describe(role, $"{Sanitize(name)} id={Sanitize(state.Id.Value)}", new(state.RunningState, state.IsSubscribed, state.NextEventSequenceNumber, state.LastHandledEventSequenceNumber, state.TailEventSequenceNumber));

    static string DescribeObserver(string role, string name, ReducerState state) =>
        Describe(role, Sanitize(name), new(state.RunningState, state.IsSubscribed, state.NextEventSequenceNumber, state.LastHandledEventSequenceNumber, state.TailEventSequenceNumber));

    static string DescribeObserver(string role, string name, ProjectionState state) =>
        Describe(role, Sanitize(name), new(state.RunningState, state.IsSubscribed, state.NextEventSequenceNumber, state.LastHandledEventSequenceNumber, state.TailEventSequenceNumber));

    static string Describe(string role, string identity, ObserverProgress progress) =>
        $"{role} {identity}: state={progress.Running} subscribed={progress.Subscribed} next={progress.Next.Value} lastHandled={progress.LastHandled.Value} tail={progress.Tail.Value}";

    static string Sanitize(string value) =>
        Cap(string.Concat(value.Take(MaxIdentifierLength + 1).Select(_ => IsUnsafe(_) ? '?' : _)), MaxIdentifierLength);

    static bool IsUnsafe(char character) =>
        char.IsControl(character) || char.GetUnicodeCategory(character) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    static string Cap(string value, int length) => value.Length <= length ? value : value[..(length - TruncatedMarker.Length)] + TruncatedMarker;

    readonly record struct ObserverProgress(ObserverRunningState Running, bool Subscribed, EventSequenceNumber Next, EventSequenceNumber LastHandled, EventSequenceNumber Tail);
}
