// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Cluster.Security;

namespace Cratis.Chronicle.Storage.Sql.for_SystemStorage;

public class when_a_federation_pending_key_write_fails : Specification
{
    const string WrappedKey = "wrapped-key-marker";
    readonly FederationPendingKeyState _pending = new("renewal", DateTimeOffset.UnixEpoch, "attempt", WrappedKey, "installed");
    FederationPendingKeyStorage _storage;
    Exception _error;

    void Establish()
    {
        var database = Substitute.For<IDatabase>();
        database.Cluster().Returns(Task.FromException<DbContextScope<ClusterDbContext>>(new InvalidOperationException(WrappedKey)));
        _storage = new(database);
    }

    async Task Because() => _error = await Catch.Exception(() => _storage.Save(_pending));

    [Fact] void should_not_report_the_key_in_the_message() => _error.Message.ShouldNotContain(WrappedKey);
    [Fact] void should_not_include_the_original_error_in_the_details() => _error.ToString().ShouldNotContain(WrappedKey);
}
