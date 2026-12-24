// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

public abstract class and_there_is_no_row<THarness> : given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    LastHandledPosition _result;

    async Task Because() => _result = await _sink.GetLastHandledPosition(_key);

    [Fact] public void should_report_no_row() => _result.ShouldEqual(LastHandledPosition.NoRow);
}
