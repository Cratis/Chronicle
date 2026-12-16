// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Provides fault control and live evidence from the owned cluster.
/// </summary>
/// <param name="environment">The started environment for this case.</param>
internal sealed class DockerRecoveryTopology(TwoKernelDockerEnvironment environment) : IRecoveryTopology
{
    readonly int[] _manualStarts = new int[2];
    readonly int[] _oomsBeforeStart = new int[2];

    /// <inheritdoc/>
    public (string ClusterId, IPEndPoint First, IPEndPoint Second) ExpectedPair =>
        (environment.RunId, new(environment.First.Address, DockerClusterKernel.SiloPort), new(environment.Second.Address, DockerClusterKernel.SiloPort));

    /// <inheritdoc/>
    public async Task<RecoverySnapshot> Inspect(CancellationToken cancellation) => new(
        await ReadKernel(RecoveryKernel.First, cancellation),
        await ReadKernel(RecoveryKernel.Second, cancellation),
        await environment.ReadActiveMembers(cancellation),
        await MongoClusterMembership.HasDeadMember(environment.MongoConnection, environment.RunId, cancellation));

    /// <inheritdoc/>
    public Task PauseBoth(CancellationToken cancellation) =>
        Task.WhenAll(environment.First.Pause(cancellation), environment.Second.Pause(cancellation));

    /// <inheritdoc/>
    public Task ResumeBoth(CancellationToken cancellation) =>
        Task.WhenAll(environment.First.Unpause(cancellation), environment.Second.Unpause(cancellation));

    /// <inheritdoc/>
    public async Task Restart(RecoveryKernel kernel, CancellationToken cancellation)
    {
        var target = Kernel(kernel);
        await target.Stop(cancellation);

        // Inspect the stopped container: a manual start would erase the last exit's OOM flag.
        if ((await target.ReadLifecycle(cancellation)).OOMKilled) _oomsBeforeStart[(int)kernel]++;
        await target.Restart(cancellation);
        _manualStarts[(int)kernel]++;
        await target.WaitForReady(cancellation);
    }

    DockerClusterKernel Kernel(RecoveryKernel kernel) => kernel == RecoveryKernel.First ? environment.First : environment.Second;

    async Task<KernelRecoveryEvidence> ReadKernel(RecoveryKernel kernel, CancellationToken cancellation)
    {
        var target = Kernel(kernel);
        var state = await target.ReadLifecycle(cancellation);

        // The run containers have no Docker restart policy. The adapter owns all manual starts.
        var starts = 1 + _manualStarts[(int)kernel] + state.RestartCount;
        var ooms = _oomsBeforeStart[(int)kernel] + (state.OOMKilled ? 1 : 0);
        return new(state, target.MemoryLimitVerified, starts, ooms);
    }
}
