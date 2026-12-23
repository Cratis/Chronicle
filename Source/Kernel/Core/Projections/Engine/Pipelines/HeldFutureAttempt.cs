// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Represents the outcome of an attempt to resolve a future that waits as a reference, so that its event is not read again on every event.
/// </summary>
/// <param name="ParentKey">The parent key read from the event, or null when the attempt failed.</param>
/// <param name="ReadAt">When the event was read.</param>
/// <remarks>
/// A parent key can hold a released personal value: it stays in memory and is never stored, logged or sent.
/// </remarks>
internal sealed record HeldFutureAttempt(Key? ParentKey, DateTimeOffset ReadAt)
{
    /// <summary>
    /// How long the parent key is held after its event was read, no matter how busy the pipeline is.
    /// </summary>
    internal static readonly TimeSpan ParentKeyLifetime = TimeSpan.FromMinutes(30);

    /// <summary>
    /// How long a failed attempt is held. The parent can already exist, so the wait is short, but long enough to avoid a read for every event during an outage.
    /// </summary>
    internal static readonly TimeSpan FailureLifetime = TimeSpan.FromMinutes(1);

    /// <summary>Gets how long this attempt is held after its event was read.</summary>
    internal TimeSpan Lifetime => ParentKey is null ? FailureLifetime : ParentKeyLifetime;

    /// <inheritdoc/>
    public override string ToString() => $"{nameof(HeldFutureAttempt)} {{ {nameof(ReadAt)} = {ReadAt:O} }}";
}
