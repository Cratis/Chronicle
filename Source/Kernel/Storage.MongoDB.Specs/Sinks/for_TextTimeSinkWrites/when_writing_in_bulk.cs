// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_writing_in_bulk : given.a_text_time_container_collection
{
    UpdateOneModel<BsonDocument> _guarded;
    UpdateManyModel<BsonDocument> _many;
    ReplaceOneModel<BsonDocument> _replace;
    DeleteOneModel<BsonDocument> _delete;
    DeleteManyModel<BsonDocument> _deleteMany;
    WriteModel<BsonDocument>[] _requests;
    readonly List<WriteModel<BsonDocument>[]> _attempts = [];
    readonly List<bool?> _bypass = [];

    void Establish()
    {
        var filter = new BsonDocument("_id", "one");
        _guarded = new(filter, Update) { IsUpsert = true };
        _many = new(filter, Update);
        _replace = new(filter, new BsonDocument("_id", "one"));
        _delete = new(filter);
        _deleteMany = new(filter);
        _requests = [_guarded, _many, _replace, _delete, _deleteMany];
        _collection.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _attempts.Add(call.Arg<IEnumerable<WriteModel<BsonDocument>>>().ToArray());
                _bypass.Add(call.Arg<BulkWriteOptions>().BypassDocumentValidation);
                return _attempts.Count == 1
                    ? Task.FromException<BulkWriteResult<BsonDocument>>(server_errors.Bulk(0, ServerErrorCategory.DuplicateKey, 11000, "E11000 duplicate key error index: _id_", _requests))
                    : Task.FromResult<BulkWriteResult<BsonDocument>>(new BulkWriteResult<BsonDocument>.Acknowledged(3, 0, 0, 0, 0, _requests, []));
            });
    }

    Task Because() => _writes.BulkWrite(_collection, _requests, new HashSet<WriteModel<BsonDocument>> { _guarded }, CancellationToken.None);

    [Fact] void should_send_the_given_models() => _attempts[0].SequenceEqual(_requests, ReferenceEqualityComparer.Instance).ShouldBeTrue();
    [Fact] void should_continue_past_the_rejected_guarded_upsert() => _attempts[1].SequenceEqual(_requests.Skip(1), ReferenceEqualityComparer.Instance).ShouldBeTrue();
    [Fact] void should_hint_every_write() => new[] { _guarded.Hint, _many.Hint, _replace.Hint, _delete.Hint, _deleteMany.Hint }.All(hint => hint == TextTimeContainer.IndexName).ShouldBeTrue();
    [Fact] void should_bypass_the_validator() => _bypass.TrueForAll(bypass => bypass == true).ShouldBeTrue();
}
