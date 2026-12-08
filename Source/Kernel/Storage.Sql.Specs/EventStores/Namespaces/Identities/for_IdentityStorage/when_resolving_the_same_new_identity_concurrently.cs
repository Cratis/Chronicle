// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Identities.for_IdentityStorage;

public class when_resolving_the_same_new_identity_concurrently : a_sqlite_identity_store
{
    readonly TaskCompletionSource _releaseDatabaseAccess = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IdentityId[] _resolvedIds;
    Guid[] _storedIds;

    void Establish()
    {
        // Suspend database access until all callers have started, even when SQLite completes synchronously.
        Database.Namespace("store", "tenant").Returns(async _ =>
        {
            await _releaseDatabaseAccess.Task;
            return new DbContextScope<NamespaceDbContext>(CreateContext(), () => { });
        });
    }

    async Task Because()
    {
        var lookups = Enumerable.Range(0, 4)
                                .Select(index => Storage.GetSingleFor(new Concepts.Identities.Identity(string.Empty, "Name", index % 2 == 0 ? "username" : "USERNAME")))
                                .ToArray();
        _releaseDatabaseAccess.SetResult();
        _resolvedIds = await Task.WhenAll(lookups).WaitAsync(TimeSpan.FromSeconds(30));

        await using var context = CreateContext();
        _storedIds = await context.Identities.Select(_ => _.Id).ToArrayAsync();
    }

    [Fact] void should_return_the_same_id_to_all_callers() => _resolvedIds.Distinct().ShouldContainOnly(_resolvedIds[0]);
    [Fact] void should_insert_exactly_one_identity_with_that_id() => _storedIds.ShouldContainOnly(_resolvedIds[0].Value);
}
