// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

public abstract class and_the_newer_write_was_made_in_a_bulk_window<THarness> : given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    LastHandledPosition _beforeDelivery;
    LastHandledPosition _afterDelivery;
    SinkWriteResult _redelivery;

    async Task Because()
    {
        _beforeDelivery = await _sink.GetLastHandledPosition(_key);
        await _sink.BeginBulk();
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(1), 12UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        _afterDelivery = await _sink.GetLastHandledPosition(_key);
        _redelivery = await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 12UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        await _sink.GetLastHandledPosition(_key);
    }

    [Fact] public void should_distinguish_the_position_before_delivery_from_the_position_written_by_the_delivery()
    {
        _beforeDelivery.ShouldEqual(LastHandledPosition.NoRow);
        _afterDelivery.ShouldEqual(LastHandledPosition.At(12UL));
    }

    [Fact] public async Task should_not_change_the_row_when_redelivered_at_its_own_position()
    {
        _redelivery.FailedPartitions.ShouldBeEmpty();
        (await CurrentCount()).ShouldEqual(1);
    }
}
