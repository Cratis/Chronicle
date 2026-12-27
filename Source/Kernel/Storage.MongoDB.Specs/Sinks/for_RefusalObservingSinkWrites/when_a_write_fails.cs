// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_RefusalObservingSinkWrites;

public class when_a_write_fails : Specification
{
    RefusalObservingSinkWrites _writes;
    IMongoCollection<BsonDocument> _collection;
    MongoWriteException _refusal;
    Exception _refused;
    Exception _refusedDelete;
    readonly List<string> _observed = [];

    void Establish()
    {
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _collection.CollectionNamespace.Returns(new CollectionNamespace("database", "things"));
        _refusal = server_errors.Write(server_errors.ValidationFailed);
        var inner = Substitute.For<ISinkWrites>();
        inner.UpdateOne(_collection, Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>())
            .Returns(Task.FromException<UpdateResult>(_refusal));
        inner.UpdateMany(_collection, Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>())
            .Returns(Task.FromException<UpdateResult>(new TimeoutException()));
        inner.DeleteOne(_collection, Arg.Any<FilterDefinition<BsonDocument>>()).Returns(Task.FromException<DeleteResult>(_refusal));
        _writes = new(inner, _observed.Add);
    }

    async Task Because()
    {
        var filter = new BsonDocument("_id", "one");
        var update = new BsonDocument("$set", new BsonDocument("name", "value"));
        _refused = await Catch.Exception(() => _writes.UpdateOne(_collection, filter, update, new UpdateOptions()));
        _refusedDelete = await Catch.Exception(() => _writes.DeleteOne(_collection, filter));
        await Catch.Exception(() => _writes.UpdateMany(_collection, filter, update, new UpdateOptions()));
    }

    [Fact] void should_pass_the_refusal_on_unchanged() => ReferenceEquals(_refused, _refusal).ShouldBeTrue();
    [Fact] void should_pass_the_refused_delete_on_unchanged() => ReferenceEquals(_refusedDelete, _refusal).ShouldBeTrue();
    [Fact] void should_report_only_the_refusals() => _observed.ToArray().ShouldEqual(["things", "things"]);
}
