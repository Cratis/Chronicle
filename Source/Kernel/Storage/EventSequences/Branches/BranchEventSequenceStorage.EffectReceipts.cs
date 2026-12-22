// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <content>
/// Effect receipts written to the branch's own storage.
/// </content>
public partial class BranchEventSequenceStorage : IEffectReceiptStorage
{
    IEffectReceiptStorage OwnReceipts => own as IEffectReceiptStorage ?? throw new OccurrencesStorageNotSupported();

    /// <inheritdoc/>
    public Task<EffectReceipt?> GetEffectReceipt(string id) => OwnReceipts.GetEffectReceipt(id);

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
    public Task<EffectReceiptWriteResult> AppendManyWithEffectReceipt(IEnumerable<EventToAppendToStorage> events, EffectReceipt receipt) => OwnReceipts.AppendManyWithEffectReceipt(events, receipt);
}
