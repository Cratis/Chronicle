// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

/// <summary>
/// Every sink is held to the exactly-once contract, so every sink must answer that it can guarantee it.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the implementation under specification.</typeparam>
public abstract class and_the_sink_is_asked_whether_it_can<THarness> : for_ISink.given.a_counter_written_by_several_partitions<THarness>
    where THarness : ISinkHarness, new()
{
    bool _can;

    async Task Because() => _can = await _sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document);

    [Fact] public void should_guarantee_exactly_once_writes() => _can.ShouldBeTrue();
}
