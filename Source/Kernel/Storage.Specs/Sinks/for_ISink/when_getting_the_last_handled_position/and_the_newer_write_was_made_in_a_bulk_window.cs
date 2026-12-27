// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

public abstract class and_the_newer_write_was_made_in_a_bulk_window<THarness> : given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    LastHandledPosition _result;

    async Task Establish()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 12UL);
    }

    async Task Because() => _result = await _sink.GetLastHandledPosition(_key);

    [Fact] public void should_report_the_position() => _result.ShouldEqual(LastHandledPosition.At(12UL));
}
