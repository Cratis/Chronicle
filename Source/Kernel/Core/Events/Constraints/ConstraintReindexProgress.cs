// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Collects the <see cref="ConstraintReindexCoverage"/> of one attempt to start owed rebuilds, whose namespaces run concurrently.
/// </summary>
/// <param name="covered">The indexes covered by earlier attempts.</param>
internal sealed class ConstraintReindexProgress(IEnumerable<ConstraintIndexTarget> covered)
{
    readonly ConcurrentDictionary<ConstraintIndexTarget, byte> _covered = new(covered.Distinct().Select(target => KeyValuePair.Create(target, (byte)0)));
    readonly ConcurrentQueue<ConstraintReindexShortfall> _shortfalls = [];

    /// <summary>
    /// Gets the coverage collected so far.
    /// </summary>
    public ConstraintReindexCoverage Coverage => new([.. _covered.Keys], [.. _shortfalls]);

    /// <summary>
    /// Get the changes no earlier attempt has covered.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/>.</param>
    /// <param name="changes">The changes the event sequence needs a rebuild for.</param>
    /// <returns>The changes that still need one.</returns>
    public IReadOnlyCollection<ConstraintDefinitionChange> NotCovered(EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IEnumerable<ConstraintDefinitionChange> changes) =>
        [.. changes.Where(change => !_covered.ContainsKey(new(@namespace, eventSequenceId, change.Name)))];

    /// <summary>
    /// Record what became of the requested changes.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/>.</param>
    /// <param name="changes">The requested changes.</param>
    /// <param name="waiting">The constraints that are only waiting for a rebuild.</param>
    public void Requested(EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IEnumerable<ConstraintDefinitionChange> changes, IReadOnlyCollection<ConstraintReindexWaiting> waiting)
    {
        foreach (var change in changes)
        {
            var reason = waiting.FirstOrDefault(_ => _.Name == change.Name)?.Reason;
            if (reason is null)
            {
                _covered.TryAdd(new(@namespace, eventSequenceId, change.Name), 0);
            }
            else
            {
                _shortfalls.Enqueue(new(@namespace, eventSequenceId, change.Name, reason));
            }
        }
    }

    /// <summary>
    /// Record a failure that leaves every constraint owed for what it concerns.
    /// </summary>
    /// <param name="namespace">The namespace, or null when the namespaces could not be listed.</param>
    /// <param name="eventSequenceId">The event sequence, or null when it could not be determined.</param>
    /// <param name="reason">The reason.</param>
    public void Failed(EventStoreNamespaceName? @namespace, EventSequenceId? eventSequenceId, string reason) =>
        _shortfalls.Enqueue(new(@namespace, eventSequenceId, null, reason));
}
