// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Secrets;
using Cratis.Chronicle.Storage.Sql.Cluster.Secrets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_SecretStorage;

public class when_keeping_secrets : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    SqliteConnection _anchor;
    string _connectionString;
    SecretStorage _storage;
    SecretRecord _replaced;
    IEnumerable<SecretRecord> _global;
    IEnumerable<SecretRecord> _orders;
    IEnumerable<SecretRecord> _other;
    bool _removed;
    bool _removedAgain;
    SecretRecord _afterRemoval;

    async Task Establish()
    {
        _connectionString = $"Data Source=secrets_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _anchor = new SqliteConnection(_connectionString);
        await _anchor.OpenAsync();
        await using (var context = CreateContext())
        {
            // The migrations create the table, so this proves the migration as well as the storage.
            await context.Database.MigrateAsync();
        }

        var database = Substitute.For<IDatabase>();
        database.Cluster().Returns(_ => Task.FromResult(new DbContextScope<ClusterDbContext>(CreateContext(), () => { })));
        _storage = new SecretStorage(database);
    }

    async Task Because()
    {
        await _storage.Save(new("", "", "api-key", "first", _now));
        await _storage.Save(new("", "", "api-key", "second", _now));
        await _storage.Save(new("orders", "", "api-key", "store", _now));
        await _storage.Save(new("orders", "tenant-a", "api-key", "namespace", _now));
        await _storage.Save(new("billing", "", "other", "billing", _now));
        _replaced = await _storage.Get("", "", "api-key");
        _global = await _storage.GetGlobal();
        _orders = await _storage.GetForEventStore("orders");
        _other = await _storage.GetForEventStore("billing");
        _removed = await _storage.Remove("orders", "tenant-a", "api-key");
        _removedAgain = await _storage.Remove("orders", "tenant-a", "api-key");
        _afterRemoval = await _storage.Get("orders", "tenant-a", "api-key");
    }

    void Destroy() => _anchor.Dispose();

    ClusterDbContext CreateContext() => new(new DbContextOptionsBuilder<ClusterDbContext>().UseSqlite(_connectionString).AddConceptAsSupport().IgnoringManyServiceProviders().Options);

    [Fact] void should_replace_a_secret_with_the_same_scope_and_name() => _replaced.ProtectedValue.ShouldEqual("second");
    [Fact] void should_keep_one_global_secret() => _global.Count().ShouldEqual(1);
    [Fact] void should_list_the_event_store_and_its_namespaces() => _orders.Count().ShouldEqual(2);
    [Fact] void should_not_list_another_event_stores_secrets() => _other.Single().Name.ShouldEqual("other");
    [Fact] void should_remove_a_secret() => _removed.ShouldBeTrue();
    [Fact] void should_report_removing_what_is_gone() => _removedAgain.ShouldBeFalse();
    [Fact] void should_not_find_a_removed_secret() => _afterRemoval.ShouldBeNull();
}
