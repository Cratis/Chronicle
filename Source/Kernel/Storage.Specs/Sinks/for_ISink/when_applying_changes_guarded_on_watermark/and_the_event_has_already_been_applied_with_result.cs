// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_guarded_on_watermark;

/// <summary>
/// A rejected redelivery reports that the write was superseded.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_the_event_has_already_been_applied_with_result<THarness> : for_ISink.given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    SinkWriteResult _result;
    int _count;

    async Task Establish() =>
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);

    async Task Because()
    {
        _result = await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 42UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        _count = await CurrentCount();
    }

    [Fact] public void should_report_it_superseded() => _result.IsSuperseded.ShouldBeTrue();
    [Fact] public void should_not_apply_the_event() => _count.ShouldEqual(1);
}
