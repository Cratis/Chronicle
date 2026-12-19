// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_with_an_effect_receipt;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_transient_transaction_error_outlasts_the_retries(ReplicaSetMongoDBFixture fixture) : given.a_receipt_writer_behind_an_open_transaction(fixture)
{
    EffectReceiptWriteResult _result;
    EffectReceipt? _stored;
    ulong _count;

    async Task Because()
    {
        _result = await _writer.AppendManyWithEffectReceipt([EventAt(0)], Receipt(0));
        await _blocker.AbortTransactionAsync();
        _stored = await _storage.GetEffectReceipt(_receiptId);
        _count = (await _storage.GetCount()).Value;
    }

    [Fact] void should_report_the_transaction_as_conflicted() => _result.ShouldEqual(EffectReceiptWriteResult.TransactionConflicted);
    [Fact] void should_attempt_the_transaction_the_bounded_number_of_times() => _receiptInserts.ShouldEqual(EventSequenceStorage.EffectReceiptTransactionAttempts);
    [Fact] void should_store_no_receipt() => _stored.ShouldBeNull();
    [Fact] void should_append_no_events() => _count.ShouldEqual(0UL);
}
