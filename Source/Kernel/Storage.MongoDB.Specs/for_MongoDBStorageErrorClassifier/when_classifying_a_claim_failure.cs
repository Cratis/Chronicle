// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageErrorClassifier;

public class when_classifying_a_claim_failure : Specification
{
    const string RowKey = "private-row-key";

    readonly MongoDBStorageErrorClassifier _classifier = new();
    readonly ConnectionId _connection = new(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_preserve_timeouts_without_retaining_the_original_error(bool driverTimeout)
    {
        Exception timeout = driverTimeout
            ? new MongoExecutionTimeoutException(_connection, RowKey, new BsonDocument("code", 50))
            : new TimeoutException(RowKey);
        var error = new InvalidOperationException(RowKey, new AggregateException(new FormatException(), timeout));
        var wrapped = new SinkClaimTransactionFailed(error);

        wrapped.ToFailureKind().ShouldEqual(FailureKind.Timeout);
        _classifier.IsTransient(wrapped).ShouldBeTrue();
        wrapped.InnerException.ShouldBeOfExactType<TimeoutException>();
        ReferenceEquals(wrapped.InnerException, timeout).ShouldBeFalse();
        wrapped.InnerException!.InnerException.ShouldBeNull();
        wrapped.ToString().ShouldNotContain(RowKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_preserve_the_retry_decision_and_only_safe_driver_details(bool retryable)
    {
        var error = new MongoCommandException(_connection, RowKey, new BsonDocument("_id", RowKey), new BsonDocument("code", 91));
        if (retryable)
        {
            error.AddErrorLabel("RetryableWriteError");
        }

        var wrapped = new SinkClaimTransactionFailed(new InvalidOperationException(RowKey, error));

        _classifier.IsTransient(wrapped).ShouldEqual(retryable);
        wrapped.ToFailureKind().ShouldEqual(FailureKind.Handling);
        wrapped.InnerException.ShouldBeNull();
        wrapped.Message.ShouldContain(nameof(MongoCommandException));
        wrapped.Message.ShouldContain("91");
        wrapped.ToString().ShouldNotContain(RowKey);
    }
}
