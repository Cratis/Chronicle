// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Chaos;

/// <summary>Fault and evidence operations for a fresh owned two-kernel environment.</summary>
internal interface IRecoveryTopology
{
    /// <summary>Gets the expected cluster and its advertised endpoints.</summary>
    (string ClusterId, IPEndPoint First, IPEndPoint Second) ExpectedPair { get; }

    /// <summary>Reads lifecycle and membership evidence, without deciding a verdict.</summary>
    /// <param name="cancellation">The case lifetime.</param>
    /// <returns>The observed snapshot.</returns>
    Task<RecoverySnapshot> Inspect(CancellationToken cancellation);

    /// <summary>Pauses both kernels as one fault.</summary>
    /// <param name="cancellation">The case lifetime.</param>
    /// <returns>Completion when both kernels have been paused.</returns>
    Task PauseBoth(CancellationToken cancellation);

    /// <summary>Unpauses both kernels together; case teardown is responsible for cleanup if cancelled.</summary>
    /// <param name="cancellation">The case lifetime.</param>
    /// <returns>Completion when both kernels have been resumed.</returns>
    Task ResumeBoth(CancellationToken cancellation);

    /// <summary>Restarts only the named kernel and waits for its endpoint to serve again.</summary>
    /// <param name="kernel">The one kernel to restart.</param>
    /// <param name="cancellation">The case lifetime.</param>
    /// <returns>Completion once the restarted endpoint is serving.</returns>
    Task Restart(RecoveryKernel kernel, CancellationToken cancellation);
}
