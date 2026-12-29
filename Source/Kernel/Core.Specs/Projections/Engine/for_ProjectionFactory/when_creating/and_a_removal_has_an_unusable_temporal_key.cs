// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_removal_has_an_unusable_temporal_key : given.a_keyed_projection_pipeline
{
    [Theory]
    [InlineData("not-a-date")]
    [InlineData("")]
    async Task should_not_remove_a_row_keyed_by_a_real_minimum_date(string input)
    {
        _readModel.Schemas[ReadModelGeneration.First].Properties["id"].Format = "date";
        _definition = _definition.WithoutChildren().WithoutFrom()
            .WithFrom(_valueChanged, _definition.From[_valueChanged] with { Key = "day" })
            .WithRemovedWith(_unrelated, new("day", null));
        await Start();
        await Handle(_valueChanged, 31, ("day", DateOnly.MinValue), ("value", "keep me"));
        _sink.Collection.Keys.ShouldContainOnly(DateOnly.MinValue);

        var removal = await _pipeline.Handle(Event(_unrelated, 32, "unrelated-source", ("day", input)));

        removal.IsUnresolvable.ShouldBeTrue();
        removal.FailedPartitions.ShouldBeEmpty();
        _sink.Collection.Keys.ShouldContainOnly(DateOnly.MinValue);
        ((IDictionary<string, object?>)_sink.Collection[DateOnly.MinValue])["lastValue"].ShouldEqual("keep me");
    }
}
