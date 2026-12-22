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

        var receiptOrigin = origin is MirroredEventSequenceStorage mirror ? mirror.Production : origin;
        if (receiptOrigin is not IEffectReceiptStorage receipts ||
            await receipts.GetEffectReceipt(id) is not { } inherited || !IsWithinFork(inherited, fork))
        {
            return (null, false);
        }

        // The first own append may have fixed the fork (and recorded this receipt) after our first read.
        local = await readOwn(id);
        return local is null ? (inherited, true) : (local, false);
    }

    static bool IsWithinFork(EffectReceipt receipt, EventSequenceNumber fork) => receipt is
        {
            Outcome: EffectOutcome.Appended,
            EventSequenceId.IsEventLog: true,
            FirstSequenceNumber: { IsActualValue: true } first,
            LastSequenceNumber: { } last
        } && first.Value <= last.Value && IsUpTo(last, fork);
}
