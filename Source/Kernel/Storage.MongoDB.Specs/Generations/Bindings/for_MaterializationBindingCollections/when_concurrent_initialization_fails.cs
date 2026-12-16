// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Bindings.for_MaterializationBindingCollections;

public class when_concurrent_initialization_fails : Specification
{
    readonly TaskCompletionSource _firstCreate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly InvalidOperationException _failure = new("Initialization failed");
    IMongoDatabase _database;
    Exception _firstFailure;
    Exception _concurrentFailure;
    Exception _retryFailure;

    void Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        _database.Client.Returns(Substitute.For<IMongoClient>());
        _database.DatabaseNamespace.Returns(new DatabaseNamespace("bindings"));
        _database.CreateCollectionAsync(WellKnownCollectionNames.MaterializationBindings).Returns(_firstCreate.Task, Task.CompletedTask);
    }

    async Task Because()
    {
        var first = MaterializationBindingCollections.Ensure(_database);
        var concurrent = MaterializationBindingCollections.Ensure(_database);
        _firstCreate.SetException(_failure);
        _firstFailure = await Catch.Exception(() => first);
        _concurrentFailure = await Catch.Exception(() => concurrent);
        _retryFailure = await Catch.Exception(() => MaterializationBindingCollections.Ensure(_database));
    }

    [Fact]
    void should_share_the_failed_attempt()
    {
        _firstFailure.ShouldEqual(_failure);
        _concurrentFailure.ShouldEqual(_failure);
    }

    [Fact] void should_allow_a_retry() => _retryFailure.ShouldBeNull();
}
