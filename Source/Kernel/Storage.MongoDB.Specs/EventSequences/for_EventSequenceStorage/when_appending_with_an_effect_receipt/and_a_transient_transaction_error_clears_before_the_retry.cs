// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_with_an_effect_receipt;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_transient_transaction_error_clears_before_the_retry(ReplicaSetMongoDBFixture fixture) : given.a_receipt_writer_behind_an_open_transaction(fixture)
{
    EffectReceiptWriteResult _result;
    EffectReceipt _stored;
    ulong _count;

    void Establish() => _gateFirstFailure = 1;

    async Task Because()
    {
        var append = _writer.AppendManyWithEffectReceipt([EventAt(0)], Receipt(0));
        await _conflicted.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await _blocker.AbortTransactionAsync();
        _release.Set();
        _result = await append;
        _stored = (await _storage.GetEffectReceipt(_receiptId))!;
        _count = (await _storage.GetCount()).Value;
    }

    [Fact] void should_write_the_receipt() => _result.ShouldEqual(EffectReceiptWriteResult.Written);
    [Fact] void should_store_the_receipt_with_its_event() => _stored.FirstSequenceNumber!.Value.ShouldEqual(0UL);
    [Fact] void should_append_the_event_once() => _count.ShouldEqual(1UL);
}
