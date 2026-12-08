// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;

public class an_existing_application : Specification
{
    SqliteConnection _connection;
    protected DbContextOptions<ClusterDbContext> _options;
    protected ApplicationStorage _storage;
    protected Application _original;

    async Task Establish()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _options = new DbContextOptionsBuilder<ClusterDbContext>()
            .UseSqlite(_connection).AddConceptAsSupport().WithoutServiceProviderCaching().Options;
        await using (var context = new ClusterDbContext(_options))
        {
            await context.Database.EnsureCreatedAsync();
        }

        var database = Substitute.For<IDatabase>();
        database.Cluster().Returns(_ => Task.FromResult(new DbContextScope<ClusterDbContext>(new ClusterDbContext(_options), () => { })));
        _storage = new ApplicationStorage(database);
        _original = new Application
        {
            Id = Guid.NewGuid(),
            ClientId = "spec-client",
            Permissions = ["ept:token"],
            Properties = Settings("""{"enabled":true,"level":1}"""),
        };
        await _storage.Create(_original);
    }

    void Destroy()
    {
        _storage.Dispose();
        _connection.Dispose();
    }

    protected static ImmutableDictionary<PropertyName, JsonElement> Settings(string json) =>
        ImmutableDictionary<PropertyName, JsonElement>.Empty.Add("settings", JsonSerializer.Deserialize<JsonElement>(json));
}
