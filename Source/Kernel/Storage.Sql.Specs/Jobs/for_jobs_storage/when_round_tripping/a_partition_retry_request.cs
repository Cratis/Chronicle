// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Storage.Sql.Jobs.for_jobs_storage.when_round_tripping;

public class a_partition_retry_request : given.a_jobs_database
{
    readonly Guid _recoveryToken = Guid.NewGuid();
    RetryFailedPartitionRequest _result;
    RetryFailedPartitionRequest _older;

    async Task Because()
    {
        var request = new RetryFailedPartitionRequest(
            new("observer", "event-store", "namespace", EventSequenceId.Log),
            ObserverType.Reactor,
            (Key)"partition",
            42UL,
            [])
        {
            RecoveryToken = _recoveryToken
        };

        _result = await RoundTripRequest(request);
        _older = await RoundTripRequest(request, "recoveryToken");
    }

    [Fact] void should_keep_the_recovery_token() => _result.RecoveryToken.ShouldEqual(_recoveryToken);
    [Fact] void should_read_no_token_from_an_older_request() => _older.RecoveryToken.ShouldBeNull();
    [Fact] void should_keep_where_an_older_request_starts() => _older.FromSequenceNumber.ShouldEqual(new EventSequenceNumber(42));
}
