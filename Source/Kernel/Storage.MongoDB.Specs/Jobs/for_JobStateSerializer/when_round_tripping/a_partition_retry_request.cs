// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Storage.MongoDB.Jobs.for_JobStateSerializer.when_round_tripping;

public class a_partition_retry_request : given.a_legacy_observer_job
{
    readonly Guid _recoveryToken = Guid.NewGuid();
    RetryFailedPartitionRequest _result;
    RetryFailedPartitionRequest _older;
    bool _olderStoresToken;

    void Because()
    {
        var request = new RetryFailedPartitionRequest(_observerKey, ObserverType.Reactor, (Key)"partition", 42UL, []);
        _result = RoundTrip(request with { RecoveryToken = _recoveryToken });

        _older = RoundTrip(request, "recoveryToken");
        _olderStoresToken = _storedRequest.Contains("recoveryToken");
    }

    [Fact] void should_keep_the_recovery_token() => _result.RecoveryToken.ShouldEqual(_recoveryToken);
    [Fact] void should_store_no_token_for_an_older_request() => _olderStoresToken.ShouldBeFalse();
    [Fact] void should_read_no_token_from_an_older_request() => _older.RecoveryToken.ShouldBeNull();
    [Fact] void should_keep_where_an_older_request_starts() => _older.FromSequenceNumber.ShouldEqual(new EventSequenceNumber(42));
}
