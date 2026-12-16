// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>Orchestrates and scores a single fresh recovery case independently of Docker and worker hosting.</summary>
/// <param name="topology">The fresh owned cluster and its evidence boundary.</param>
/// <param name="startClients">Starts the worker cohort after the case verifies its baseline.</param>
/// <param name="clock">The clock for polling and deadlines.</param>
/// <param name="caseDeadline">The maximum duration of one case.</param>
internal sealed class RecoveryRig(
    IRecoveryTopology topology,
    Func<CancellationToken, Task<IReadOnlyList<IRecoveryClient>>> startClients,
    TimeProvider clock,
    TimeSpan caseDeadline)
{
    readonly TimeSpan _caseDeadline = caseDeadline > TimeSpan.Zero ? caseDeadline : throw new ArgumentOutOfRangeException(nameof(caseDeadline));

    /// <summary>Pauses both kernels and requires the original workers to lose and reapply their sessions.</summary>
    /// <param name="cancellation">Cancels the run externally rather than scoring its deadline.</param>
    /// <returns>The scored case result.</returns>
    internal Task<RecoveryResult> Reconnect(CancellationToken cancellation) => WithinDeadline(ReconnectCase, cancellation);

    /// <summary>Requires the pre-load memory limits, uninterrupted kernels and the complete set of markers.</summary>
    /// <param name="cancellation">Cancels the run externally rather than scoring its deadline.</param>
    /// <returns>The scored case result.</returns>
    internal Task<RecoveryResult> Memory(CancellationToken cancellation) => WithinDeadline(MemoryCase, cancellation);

    /// <summary>Restarts A then B, fencing both transitions with a fresh marker.</summary>
    /// <param name="cancellation">Cancels the run externally rather than scoring its deadline.</param>
    /// <returns>The scored case result.</returns>
    internal Task<RecoveryResult> RollingRestart(CancellationToken cancellation) => WithinDeadline(RollingCase, cancellation);

    static RecoveryResult Incomplete(string reason) => new(RecoveryStatus.Incomplete, reason);

    static RecoveryResult Replaced() => new(RecoveryStatus.Violation, "A worker's process generation or connection identity changed.");

    static bool SameProcess(ShapeClientState before, ShapeClientState after) =>
        before.Generation == after.Generation && before.ConnectionId == after.ConnectionId;

    static (IRecoveryClient Client, string Namespace)[] Targets(IReadOnlyList<IRecoveryClient> clients) =>
        [.. clients.SelectMany(client => client.Namespaces.Select(name => (client, name)))];

    async Task<RecoveryResult> WithinDeadline(Func<CancellationToken, Task<RecoveryResult>> run, CancellationToken cancellation)
    {
        using var deadline = new CancellationTokenSource(_caseDeadline, clock);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token);
        try
        {
            budget.Token.ThrowIfCancellationRequested();
            var result = await run(budget.Token).WaitAsync(budget.Token);
            budget.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellation.IsCancellationRequested)
        {
            return Incomplete("The case deadline expired.");
        }
        catch (TimeoutException) when (!cancellation.IsCancellationRequested)
        {
            return Incomplete("A required recovery observation timed out.");
        }
    }

    async Task<RecoveryResult> ReconnectCase(CancellationToken cancellation)
    {
        if (!IsPair(await topology.Inspect(cancellation))) return Incomplete("The initial cluster pair was not verified.");
        var clients = await StartReadyClients(cancellation);
        if (clients.Count == 0) return Incomplete("No worker cohort was available.");
        var original = clients.Select(client => client.State).ToArray();
        await topology.PauseBoth(cancellation);
        if (!await WaitForClients(clients, original, (start, now) => now.Lost > start.Lost, cancellation)) return Replaced();
        cancellation.ThrowIfCancellationRequested();
        await topology.ResumeBoth(cancellation);
        if (!await WaitForClients(clients, original, (start, now) => now.Ready && now.Applied > start.Applied, cancellation)) return Replaced();
        var projected = await RecoveryFence.Observe(Targets(clients), clock, cancellation);
        var after = await topology.Inspect(cancellation);
        if (clients.Where((client, index) => !SameProcess(original[index], client.State)).Any())
        {
            return Replaced() with { SiloDeclaredDead = after.SiloDeclaredDead };
        }
        return HasReconnectEvidence(projected, after)
            ? new(RecoveryStatus.Recovered, "The original workers lost and reapplied their sessions and projected fresh markers.", after.SiloDeclaredDead)
            : new(RecoveryStatus.Incomplete, "Projection or membership recovery evidence was missing.", after.SiloDeclaredDead);
    }

    async Task<RecoveryResult> MemoryCase(CancellationToken cancellation)
    {
        var before = await topology.Inspect(cancellation);
        if (!HasMemoryBaseline(before))
        {
            return Incomplete("Both cgroup memory limits and the initial cluster pair must be verified before load.");
        }
        var clients = await StartReadyClients(cancellation);
        if (clients.Count == 0) return Incomplete("No worker cohort was available.");
        var projected = await RecoveryFence.Observe(Targets(clients), clock, cancellation);
        var after = await topology.Inspect(cancellation);
        return RecoveryLifecycle.Verify(before, after, 0, 0) ?? (projected && IsPair(after)
            ? new(RecoveryStatus.Recovered, "All markers projected under verified memory limits without OOM or restart.")
            : Incomplete("Not all projection markers or final cluster members were observed."));
    }

    async Task<RecoveryResult> RollingCase(CancellationToken cancellation)
    {
        var before = await topology.Inspect(cancellation);
        if (!IsPair(before)) return Incomplete("The initial cluster pair was not verified.");
        var clients = await StartReadyClients(cancellation);
        if (clients.Count == 0) return Incomplete("No worker cohort was available.");
        var target = Targets(clients)[0];
        cancellation.ThrowIfCancellationRequested();
        await topology.Restart(RecoveryKernel.First, cancellation);
        var first = await FenceRestart(before, target, expectedSecond: 0, cancellation);
        if (first is not null) return first;
        cancellation.ThrowIfCancellationRequested();
        await topology.Restart(RecoveryKernel.Second, cancellation);
        return await FenceRestart(before, target, expectedSecond: 1, cancellation) ??
            new(RecoveryStatus.Recovered, "Both planned transitions occurred in order, each with an acknowledged projected marker.");
    }

    async Task<RecoveryResult?> FenceRestart(
        RecoverySnapshot before,
        (IRecoveryClient Client, string Namespace) target,
        int expectedSecond,
        CancellationToken cancellation)
    {
        var visible = await RecoveryFence.Observe([target], clock, cancellation);
        var after = await topology.Inspect(cancellation);
        return RecoveryLifecycle.Verify(before, after, 1, expectedSecond) ?? (visible && IsPair(after)
            ? null
            : Incomplete("The restart fence did not prove a fresh marker and the expected active cluster pair."));
    }

    async Task<IReadOnlyList<IRecoveryClient>> StartReadyClients(CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var clients = await startClients(cancellation);
        if (clients.Any(client => client.Namespaces.Count == 0)) return [];
        while (clients.Any(client => client.State is not { Ready: true, Applied: > 0 }))
        {
            await Task.Delay(RecoveryFence.PollInterval, clock, cancellation);
        }
        return clients;
    }

    async Task<bool> WaitForClients(
        IReadOnlyList<IRecoveryClient> clients,
        ShapeClientState[] original,
        Func<ShapeClientState, ShapeClientState, bool> condition,
        CancellationToken cancellation)
    {
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            var states = clients.Select(client => client.State).ToArray();
            if (states.Where((state, index) => !SameProcess(original[index], state)).Any()) return false;
            if (!states.Where((state, index) => !condition(original[index], state)).Any()) return true;
            await Task.Delay(RecoveryFence.PollInterval, clock, cancellation);
        }
    }

    bool HasReconnectEvidence(bool projected, RecoverySnapshot snapshot) => projected && IsPair(snapshot) && snapshot.SiloDeclaredDead.HasValue;

    bool HasMemoryBaseline(RecoverySnapshot snapshot) => IsPair(snapshot) && snapshot.First.MemoryLimitVerified && snapshot.Second.MemoryLimitVerified;

    bool IsPair(RecoverySnapshot snapshot)
    {
        var (cluster, first, second) = topology.ExpectedPair;
        return ClusterMembership.IsOneCluster(cluster, first, second, snapshot.ActiveMembers);
    }
}
