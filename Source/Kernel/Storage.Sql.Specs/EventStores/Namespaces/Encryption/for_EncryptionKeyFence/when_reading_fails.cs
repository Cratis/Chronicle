// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Encryption.for_EncryptionKeyFence;

[PerFactSpecificationLifecycle]
public class when_reading_fails() : for_EncryptionKeyStorage.given.a_key_store(Sqlite())
{
    [Fact] public Task should_be_temporary_when_the_database_is_locked() => ShouldReport(new SqliteException("busy", 5), true);
    [Fact] public Task should_be_temporary_when_it_times_out() => ShouldReport(new TimeoutException(), true);
    [Fact] public Task should_be_temporary_when_the_provider_failure_is_wrapped() => ShouldReport(new InvalidOperationException("wrapped", new TimeoutException()), true);
    [Fact] public Task should_not_be_temporary_for_another_database_failure() => ShouldReport(new SqliteException("damaged", 11), false);

    [Fact]
    public async Task should_not_be_temporary_when_the_stored_fence_is_damaged()
    {
        await ReadExternalFence();
        await _harness.Execute("UPDATE EncryptionKeyExternalFences SET Seal = 'damaged'");
        TemporaryIn(await Catch.Exception(ReadExternalFence)).ShouldBeFalse();
    }

    [Fact]
    public async Task should_not_be_temporary_when_the_stored_version_is_out_of_range()
    {
        await ReadExternalFence();
        await _harness.Execute("UPDATE EncryptionKeyExternalFences SET Version = '-1'");
        TemporaryIn(await Catch.Exception(ReadExternalFence)).ShouldBeFalse();
    }

    [Fact]
    public async Task should_not_release_an_empty_value_when_the_key_read_fails_after_the_fence_was_read()
    {
        var fenceWasRead = false;
        EncryptionKeyIdentifier identifier = "subject";
        var storage = Substitute.For<IEncryptionKeyStorage>();
        storage.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, identifier).Returns(async _ =>
        {
            var fence = await _harness.Storage.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, identifier);
            fenceWasRead = true;
            _harness.Interceptor = new FailingReads(new InvalidOperationException("wrapped", new TimeoutException()));
            return fence;
        });
        storage.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, identifier)
            .Returns(_ => _harness.Storage.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, identifier));

        var failure = await Catch.Exception(() => ReleaseKeys.TryGetForReleaseOrEmpty(storage, EventStoreName.NotSet, EventStoreNamespaceName.NotSet, identifier));
        fenceWasRead.ShouldBeTrue();
        failure.ShouldBeOfExactType<EncryptionKeyStoreNotResponding>();
    }

    async Task ShouldReport(Exception cause, bool temporary)
    {
        _harness.Interceptor = new FailingReads(cause);
        TemporaryIn(await Catch.Exception(ReadExternalFence)).ShouldEqual(temporary);
        TemporaryIn(await Catch.Exception(() => _harness.Storage.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject"))).ShouldEqual(temporary);
    }

    static bool TemporaryIn(Exception failure)
    {
        if (failure is EncryptionKeyStoreNotResponding) return true;
        failure.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
        return failure is EncryptionKeyFenceUnavailable { IsTemporary: true };
    }

    Task ReadExternalFence() => ((IEncryptionKeyFence)_harness.Storage).ReadFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject");

    sealed class FailingReads(Exception failure) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromException<InterceptionResult<DbDataReader>>(failure);
    }
}
