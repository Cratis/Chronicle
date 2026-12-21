// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Events.Constraints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints.for_UniqueConstraintsStorage;

public abstract class UniqueConstraintsStorageSqlContract : UniqueConstraintsStorageContract
{
    protected string _connectionString;

    protected abstract Task<string> CreateDatabase();

    protected abstract DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString);

    protected override async Task<IUniqueConstraintsStorage> CreateStorage()
    {
        _connectionString = await CreateDatabase();
        var options = new DbContextOptionsBuilder<UniqueConstraintDbContext>();
        Configure(options, _connectionString).IgnoringManyServiceProviders().AddConceptAsSupport();
        var migrator = new UniqueConstraintMigrator(
            new TableMigrator<UniqueConstraintDbContext>(NullLogger<TableMigrator<UniqueConstraintDbContext>>.Instance),
            new TableMigrator<UniqueConstraintValuesDbContext>(NullLogger<TableMigrator<UniqueConstraintValuesDbContext>>.Instance),
            NullLogger<UniqueConstraintMigrator>.Instance);
        var database = Substitute.For<IDatabase>();
        database.UniqueConstraintTable(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<string>())
            .Returns(call => OpenTable(call.ArgAt<string>(2)));
        return new UniqueConstraintsStorage("store", "namespace", EventSequenceId.Log, database);

        async Task<DbContextScope<UniqueConstraintDbContext>> OpenTable(string name)
        {
            var context = new UniqueConstraintDbContext(options.Options, name, migrator);
            await context.EnsureTableExists();
            return new DbContextScope<UniqueConstraintDbContext>(context, () => { });
        }
    }
}
