// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_converting_to_a_reference;

[Collection(MongoDBCollection.Name)]
public class and_the_future_does_not_exist(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    int _converted;
    IEnumerable<ProjectionFutureId> _pending;

    async Task Because()
    {
        _converted = await _storage.ConvertToReference(_projectionId, ReferenceTo(CreateFuture(20)));
        _pending = (await _storage.GetForProjection(_projectionId)).Select(_ => _.Id).ToArray();
    }

    [Fact] void should_report_nothing_converted() => _converted.ShouldEqual(0);
    [Fact] void should_not_store_the_reference() => _pending.ShouldEqual([_future.Id]);
}
