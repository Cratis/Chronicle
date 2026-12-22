// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <content>
/// Effect receipts written to the branch's own storage and looked up through its visible origin prefix.
/// </content>
public partial class BranchEventSequenceStorage : IEffectReceiptStorage
{
    IEffectReceiptStorage OwnReceipts => own as IEffectReceiptStorage ?? throw new OccurrencesStorageNotSupported();

    /// <inheritdoc/>
    public async Task<EffectReceipt?> GetEffectReceipt(string id) => (await FindEffectReceipt(id)).Receipt;

    /// <inheritdoc/>
    public Task<IEnumerable<EffectReceipt>> GetEffectReceipts(OccurrenceId occurrenceId) => OwnReceipts.GetEffectReceipts(occurrenceId);

    /// <inheritdoc/>
    public Task<IEnumerable<EffectReceipt>> GetEffectReceiptsForOccurrences(IEnumerable<OccurrenceId> occurrenceIds) => OwnReceipts.GetEffectReceiptsForOccurrences(occurrenceIds);

    /// <inheritdoc/>
    public Task<bool> HasAppendedEffectReceiptCovering(IReadOnlyDictionary<EventSequenceId, ulong[]> selected) => own switch
    {
        IEffectReceiptStorage receipts => receipts.HasAppendedEffectReceiptCovering(selected),
        INamespaceFencedEventSequenceStorage => throw new OccurrencesStorageNotSupported(),
        _ => Task.FromResult(false)
    };

    /// <inheritdoc/>
    public async Task<EffectReceiptWriteResult> AppendManyWithEffectReceipt(IEnumerable<EventToAppendToStorage> events, EffectReceipt receipt) =>
        (await FindEffectReceipt(receipt.Id)).Receipt is not null
            ? EffectReceiptWriteResult.AlreadyRecorded
            : await OwnReceipts.AppendManyWithEffectReceipt(events, receipt);

    /// <summary>
    /// Finds a visible receipt and indicates whether the origin owns it.
    /// </summary>
    /// <param name="id">The effect receipt id.</param>
    /// <returns>The receipt, if found, and whether it is inherited.</returns>
    internal Task<(EffectReceipt? Receipt, bool Inherited)> FindEffectReceipt(string id) => FindEffectReceipt(id, OwnReceipts.GetEffectReceipt);

    /// <summary>
    /// Finds a visible receipt using the caller's storage binding for its own receipts.
    /// </summary>
    /// <param name="id">The effect receipt id.</param>
    /// <param name="readOwn">Reads from the branch's own receipt storage.</param>
    /// <returns>The receipt, if found, and whether it is inherited.</returns>
    internal async Task<(EffectReceipt? Receipt, bool Inherited)> FindEffectReceipt(string id, Func<string, Task<EffectReceipt?>> readOwn)
    {
        var local = await readOwn(id);
        if (local is not null)
        {
            return (local, false);
        }

        // A rehearsal's event view only reads through to production once its first own event is durable.
        if (await ForkPoint() is not { IsActualValue: true } fork)
        {
            return (null, false);
        }

        if (await FindInheritable(origin, id, fork) is not { } inherited)
        {
            return (null, false);
        }

        // The first own append may have fixed the fork (and recorded this receipt) after our first read.
        local = await readOwn(id);
        return local is null ? (inherited, true) : (local, false);
    }

    static async Task<EffectReceipt?> FindInheritable(IEventSequenceStorage from, string id, EventSequenceNumber fork)
    {
        var source = from is MirroredEventSequenceStorage mirror ? mirror.Production : from;
        if (source is BranchEventSequenceStorage branch)
        {
            return await branch.FindInheritableUpTo(id, fork);
        }

        return source is IEffectReceiptStorage receipts && await receipts.GetEffectReceipt(id) is { } receipt && IsWithinFork(receipt, fork)
            ? receipt
            : null;
    }

    static bool IsWithinFork(EffectReceipt receipt, EventSequenceNumber fork) => receipt is
        {
            Outcome: EffectOutcome.Appended,
            EventSequenceId.IsEventLog: true,
            FirstSequenceNumber: { IsActualValue: true } first,
            LastSequenceNumber: { } last
        } && first.Value <= last.Value && IsUpTo(last, fork);

    /// <summary>
    /// Finds the receipt a branch forked from this one inherits. A receipt of this one that cannot be inherited does not
    /// hide the receipt of an event the branch reads from further back.
    /// </summary>
    /// <param name="id">The effect receipt id.</param>
    /// <param name="upTo">The fork point of the branch inheriting.</param>
    /// <returns>The receipt, or null when there is none to inherit.</returns>
    async Task<EffectReceipt?> FindInheritableUpTo(string id, EventSequenceNumber upTo)
    {
        if (own is IEffectReceiptStorage receipts && await receipts.GetEffectReceipt(id) is { } receipt && IsWithinFork(receipt, upTo))
        {
            return receipt;
        }

        return await ForkPoint() is { IsActualValue: true } fork
            ? await FindInheritable(origin, id, fork.Value < upTo.Value ? fork : upTo)
            : null;
    }
}
