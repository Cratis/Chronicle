// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

public abstract class and_the_row_has_no_position<THarness> : given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    LastHandledPosition _result;

    async Task Establish() => await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), Concepts.Events.EventSequenceNumber.Unavailable);

    async Task Because() => _result = await _sink.GetLastHandledPosition(_key);

    [Fact] public void should_report_unknown() => _result.ShouldEqual(LastHandledPosition.Unknown);
}
