// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_state_is_removed_without_a_remove_operation : given.a_sink
{
    IEnumerable<Storage.Sinks.FailedPartition> _failures;

    protected override string? Remove => null;

    async Task Because()
    {
        var changeset = Fold("Ada", 36, 5);
        changeset.Remove();
        _failures = await _sink.ApplyChanges("customer-1", changeset, 5);
    }

    [Fact] void should_refuse_the_removal() => _failures.Single().Reason.ShouldContain("no remove operation");
    [Fact] void should_not_call_the_service() => _transport.Calls.ShouldBeEmpty();
}
