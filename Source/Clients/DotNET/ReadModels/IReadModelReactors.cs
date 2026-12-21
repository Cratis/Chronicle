// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Defines a system that discovers <see cref="IReadModelReactor"/> implementations and subscribes them to read
/// model changes.
/// </summary>
public interface IReadModelReactors : IDisposable
{
    /// <summary>
    /// Discover all read model reactors and start watching the read models they react to.
    /// </summary>
    /// <remarks>
    /// When the pending invocation queue is full, the watch or materialized observation's OnNext call blocks until
    /// there is room, for at most <see cref="ReadModelReactorOptions.PendingInvocationsWaitTimeout"/>; after that the
    /// invocation is admitted above the limit and a warning is logged. No invocations are dropped while the reactors
    /// are running. A handler must not wait for a later change of a read model that read model reactors watch: while the
    /// queue is full, that change is held back with the blocked OnNext until the wait times out.
    /// </remarks>
    void Start();

    /// <summary>
    /// Stop watching, discard queued invocations and release blocked producers without waiting for running handlers.
    /// </summary>
    void Stop();
}
