// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Occurrences;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Represents a <see cref="BranchEventSequenceStorage"/> whose own storage commits within a namespace fence, which every
/// write it receives keeps doing.
/// </summary>
/// <param name="own">The <see cref="IEventSequenceStorage"/> holding the branch's own events, committing within a namespace fence.</param>
/// <param name="origin">The <see cref="IEventSequenceStorage"/> of the origin's event log.</param>
/// <param name="forkPoint">Gets the fork point of the branch, or null when the branch is no longer open.</param>
/// <param name="rememberForkPoint">Whether a fork point found is kept.</param>
public class FencedBranchEventSequenceStorage(
    IEventSequenceStorage own,
    IEventSequenceStorage origin,
    Func<Task<EventSequenceNumber?>> forkPoint,
    bool rememberForkPoint = true) : BranchEventSequenceStorage(own, origin, forkPoint, rememberForkPoint), INamespaceFencedEventSequenceStorage
{
    INamespaceFencedEventSequenceStorage Fenced => (INamespaceFencedEventSequenceStorage)Own;

    /// <inheritdoc/>
    public Task SaveState(NamespaceCommitContext context, EventSequenceState state) => Fenced.SaveState(context, state);

    /// <inheritdoc/>
    public Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(NamespaceCommitContext context, EventToAppendToStorage @event) => Fenced.Append(context, @event);

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendMany(NamespaceCommitContext context, IEnumerable<EventToAppendToStorage> events) => Fenced.AppendMany(context, events);

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendManyWithIdentities(NamespaceCommitContext context, IEnumerable<EventToAppendToStorage> events) =>
        Fenced.AppendManyWithIdentities(context, events);

    /// <inheritdoc/>
    public Task<Option<EventPublicationReceipt>> TryGetPublication(NamespaceCommitContext context, EventPublication publication) => Fenced.TryGetPublication(context, publication);

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<string, StoredEventPublication>> TryGetPublications(NamespaceCommitContext context, IEnumerable<string> identities) =>
        Fenced.TryGetPublications(context, identities);

    /// <inheritdoc/>
    public Task<Result<EventPublicationReceipt, DuplicateEventSequenceNumber>> AppendPublication(NamespaceCommitContext context, EventPublication publication, EventToAppendToStorage @event) =>
        Fenced.AppendPublication(context, publication, @event);

    /// <inheritdoc/>
    public Task<EffectReceipt?> GetEffectReceipt(NamespaceCommitContext context, string id) => Fenced.GetEffectReceipt(context, id);

    /// <inheritdoc/>
    public Task<IEnumerable<EffectReceipt>> GetEffectReceipts(NamespaceCommitContext context, OccurrenceId occurrenceId) => Fenced.GetEffectReceipts(context, occurrenceId);

    /// <inheritdoc/>
    public Task<IEnumerable<EffectReceipt>> GetEffectReceiptsForOccurrences(NamespaceCommitContext context, IEnumerable<OccurrenceId> occurrenceIds) =>
        Fenced.GetEffectReceiptsForOccurrences(context, occurrenceIds);

    /// <inheritdoc/>
    public Task<EffectReceiptWriteResult> AppendManyWithEffectReceipt(NamespaceCommitContext context, IEnumerable<EventToAppendToStorage> events, EffectReceipt receipt) =>
        Fenced.AppendManyWithEffectReceipt(context, events, receipt);
}
