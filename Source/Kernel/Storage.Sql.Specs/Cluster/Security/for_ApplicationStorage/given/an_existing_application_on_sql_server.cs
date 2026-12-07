// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.Security;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Security.for_ApplicationStorage.given;

public class an_existing_application_on_sql_server(SqlServerFixture fixture) : Specification
{
    readonly Guid _id = Guid.NewGuid();
    string _connectionString;
    protected ApplicationStorage _storage;
    protected Application _original;

    async Task Establish()
    {
        _connectionString = await fixture.CreateDatabase();
        var options = SpecDbContextOptions.Kernel<ClusterDbContext>(_connectionString);
        await using (var context = new ClusterDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var database = Substitute.For<IDatabase>();
        database.Cluster().Returns(_ => Task.FromResult(new DbContextScope<ClusterDbContext>(new ClusterDbContext(options), static () => { })));
        _storage = new ApplicationStorage(database);
        _original = ApplicationFromAddedEvent($"fixture:{Guid.NewGuid():N}");
        await _storage.Create(_original);
    }

    async Task Destroy()
    {
        _storage?.Dispose();
        if (_connectionString is not null)
        {
            await fixture.DropDatabase(_connectionString);
        }
    }

    protected Application ApplicationFromAddedEvent(ClientSecret clientSecret) => new()
    {
        Id = _id,
        ClientId = "spec-client",
        ClientSecret = clientSecret,
        Type = "confidential",
        ConsentType = "implicit",
        Permissions = ["ept:token", "gt:client_credentials", "gt:password", "gt:refresh_token"],
    };

    protected async Task AssertOnlyOriginalApplicationRemains()
    {
        var application = (await _storage.GetAll()).Single();
        application.Id.ShouldEqual(_original.Id);
        application.ClientId.ShouldEqual(_original.ClientId);
        (application.ClientSecret == _original.ClientSecret).ShouldBeTrue();
        application.Type.ShouldEqual(_original.Type);
        application.ConsentType.ShouldEqual(_original.ConsentType);
        application.Permissions.SequenceEqual(_original.Permissions).ShouldBeTrue();
        application.Properties.ShouldBeEmpty();
    }
}
