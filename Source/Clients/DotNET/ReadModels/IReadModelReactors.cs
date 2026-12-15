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
    /// there is room. No invocations are dropped while the reactors are running.
    /// </remarks>
    void Start();

    /// <summary>
    /// Stop watching, discard queued invocations and release blocked producers without waiting for running handlers.
    /// </summary>
    void Stop();
}
