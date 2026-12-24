// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Compliance.MongoDB.for_EncryptionKeyStorage.given;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Compliance.MongoDB.for_EncryptionKeyStorage.when_getting_the_fence;

[PerFactSpecificationLifecycle]
public class and_the_read_fails : racing_encryption_key_collections
{
    static readonly ConnectionId _connection = new(new ServerId(new ClusterId(1), new DnsEndPoint("localhost", 27017)));

    [Fact] Task should_be_temporary_when_it_times_out() => ShouldReport(new TimeoutException(), true);
    [Fact] Task should_be_temporary_when_it_is_cancelled_by_its_own_timeout() => ShouldReport(new OperationCanceledException(), true);
    [Fact] Task should_be_temporary_when_the_connection_is_lost() => ShouldReport(new MongoConnectionException(_connection, "lost"), true);
    [Fact] Task should_not_be_temporary_when_the_credentials_are_refused() => ShouldReport(new MongoAuthenticationException(_connection, "refused"), false);
    [Fact] Task should_not_be_temporary_for_another_server_failure() => ShouldReport(new MongoException("other"), false);

    async Task ShouldReport(Exception cause, bool temporary)
    {
        _erasures.FindAsync(Arg.Any<FilterDefinition<EncryptionKeyErasureForIdentifier>>(), Arg.Any<FindOptions<EncryptionKeyErasureForIdentifier, EncryptionKeyErasureForIdentifier>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IAsyncCursor<EncryptionKeyErasureForIdentifier>>(cause));
        var failure = await Catch.Exception(() => _storage.GetFenceFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "identifier"));
        failure.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
        ((EncryptionKeyFenceUnavailable)failure).IsTemporary.ShouldEqual(temporary);
    }
}
