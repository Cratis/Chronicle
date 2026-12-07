// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesConverters;

public class when_comparing_a_reloaded_parent_key : Specification
{
    readonly Guid _parent = Guid.Parse("5d876adf-f7cd-474e-8bb4-2af36b01d1e6");
    bool _matches;

    void Because()
    {
        var entity = new ProjectionFutureEntity
        {
            Id = "c552bcfb-dc89-4702-8d94-d1b9400b44a4",
            EventContentJson = "{}",
            ParentKeyJson = JsonSerializer.Serialize(_parent.ToString("N"))
        };
        var future = ProjectionFuturesConverters.ToProjectionFuture(entity, JsonSerializerOptions.Default);
        _matches = KeyValueEquality.AreEqual(future.ParentKey.Value, _parent);
    }

    [Fact] void should_match_the_parent_guid() => _matches.ShouldBeTrue();
}
