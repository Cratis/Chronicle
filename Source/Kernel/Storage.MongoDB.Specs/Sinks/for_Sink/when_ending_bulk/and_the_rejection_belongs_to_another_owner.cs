// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ending_bulk;

public class and_the_rejection_belongs_to_another_owner : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition[] _otherOwnersFailures;
    FailedPartition[] _ownFailures;

    async Task Because()
    {
        _otherOwnersFailures = (await _sink.EndBulk("another-owner")).ToArray();
        _ownFailures = (await _sink.FlushBulk(Owner)).FailedPartitions.ToArray();
    }

    [Fact] void should_not_report_another_owners_failures() => _otherOwnersFailures.ShouldBeEmpty();
    [Fact] void should_leave_the_failures_for_their_own_projection_after_close() => _ownFailures.Length.ShouldEqual(2);
}
