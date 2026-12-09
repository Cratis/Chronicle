// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_reading_generation_floors;

public class and_admission_cancels_while_target_resolution_is_pending : Specification
{
    TaskCompletionSource<ResolvedConnection> _pending;
    CancellationTokenSource _admission;
    ServiceProvider _services;
    Database _database;
    Exception? _error;

    void Establish()
    {
        _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _admission = new();
        var resolution = Substitute.For<IStorageConnectionResolution>();
        resolution.Resolver.Returns(Substitute.For<ICachingConnectionResolver>());
        resolution.IsConfigured.Returns(true);
        resolution.Resolve(Arg.Any<ConnectionPurpose>(), Arg.Any<StorageConnectionKind>(), Arg.Any<string>(), Arg.Any<string>()).Returns(_pending.Task);
        resolution.RequestFor(Arg.Any<ConnectionPurpose>(), Arg.Any<StorageConnectionKind>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => StorageConnectionRequests.For(WellKnownConnectionStorage.PostgreSql, call.ArgAt<ConnectionPurpose>(0), call.ArgAt<StorageConnectionKind>(1), call.ArgAt<string>(2), call.ArgAt<string>(3)));
        _services = new ServiceCollection().AddSingleton(resolution).BuildServiceProvider();
        var options = Substitute.For<IOptions<ChronicleOptions>>();
        options.Value.Returns(new ChronicleOptions { Storage = new() { Type = StorageType.PostgreSql, ConnectionDetails = "Host=pg.example;Database=chronicle;Username=app;Password=initial" } });
        _database = new Database(_services, options, Substitute.For<IEventSequenceMigrator>(), Substitute.For<IUniqueConstraintMigrator>(), Substitute.For<IReadModelMigrator>());
    }

    async Task Because()
    {
        var read = _database.ReadGenerationFloors(_admission.Token);
        await _admission.CancelAsync();
        _error = await Catch.Exception(() => read.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact] void should_stop_floor_discovery() => (_error is OperationCanceledException).ShouldBeTrue();

    void Destroy()
    {
        _pending.TrySetCanceled();
        _admission.Dispose();
        _services.Dispose();
    }
}
