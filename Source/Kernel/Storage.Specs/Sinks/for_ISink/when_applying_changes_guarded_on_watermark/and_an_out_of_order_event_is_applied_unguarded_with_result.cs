// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_guarded_on_watermark;

/// <summary>
/// An unguarded event still reports that its write applied behind the watermark.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_an_out_of_order_event_is_applied_unguarded_with_result<THarness> : for_ISink.given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    SinkWriteResult _result;
    int _count;

    async Task Establish() =>
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);

    async Task Because()
    {
        _result = await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(2), 7UL, SinkWriteMode.Always);
        _count = await CurrentCount();
    }

    [Fact] public void should_not_report_it_superseded() => _result.IsSuperseded.ShouldBeFalse();
    [Fact] public void should_apply_the_event() => _count.ShouldEqual(2);
}
