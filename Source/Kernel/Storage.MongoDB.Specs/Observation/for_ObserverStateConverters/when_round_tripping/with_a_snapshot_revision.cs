// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_a_snapshot_revision : Specification
{
    readonly ObserverStateRevision _revision = ObserverStateRevision.New();
    ObserverState _saved;

    void Because()
    {
        var document = new ObserverState { Id = "observer", Revision = _revision.Value }.ToBsonDocument();
        _saved = BsonSerializer.Deserialize<ObserverState>(document);
    }

    [Fact] void should_preserve_the_revision() => _saved.Revision.ShouldEqual(_revision.Value);
}
