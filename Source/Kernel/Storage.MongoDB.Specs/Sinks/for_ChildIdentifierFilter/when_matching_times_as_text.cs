// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChildIdentifierFilter;

public class when_matching_times_as_text : Specification
{
    const string Text = "08:30:00.1230001";

    static readonly TimeOnly _time = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230001));

    IMongoDBConverter _inline;
    IMongoDBConverter _referenced;
    BsonDocument _inlineScalar;
    BsonDocument _referencedScalar;
    BsonDocument _composite;
    BsonDocument _compositeStoredAsScalar;

    void Establish()
    {
        _inline = ConverterFor(false, new BsonString(Text));
        _referenced = ConverterFor(true, new BsonString(Text));
    }

    void Because()
    {
        var composite = new ExpandoObject();
        ((IDictionary<string, object?>)composite)["at"] = _time;

        _inlineScalar = Render(ChildIdentifierFilter.Matching("_id", _time, _inline, "[items].id"));
        _referencedScalar = Render(ChildIdentifierFilter.Matching("_id", _time, _referenced, "[items].id"));
        _composite = Render(ChildIdentifierFilter.Matching("_id", composite, ConverterFor(false, new BsonDocument("at", Text)), "[items].id"));
        _compositeStoredAsScalar = Render(ChildIdentifierFilter.Matching("_id", composite, _inline, "[items].id"));
    }

    [Fact] void should_match_an_inline_scalar_on_the_text() => _inlineScalar.ShouldEqual(new BsonDocument("_id", Text));
    [Fact] void should_match_a_referenced_scalar_on_the_text() => _referencedScalar.ToJson().ShouldContain(Text);
    [Fact] void should_not_match_a_referenced_scalar_on_a_date() => HoldsDate(_referencedScalar).ShouldBeFalse();
    [Fact] void should_match_a_composite_on_the_text() => _composite.ToJson().ShouldContain(Text);
    [Fact] void should_not_match_a_composite_on_a_date() => HoldsDate(_composite).ShouldBeFalse();
    [Fact] void should_match_a_composite_stored_as_a_scalar_on_the_text() => _compositeStoredAsScalar.ShouldEqual(new BsonDocument("_id", new BsonDocument("at", Text)));

    static IMongoDBConverter ConverterFor(bool referenced, BsonValue stored)
    {
        var converter = Substitute.For<IMongoDBConverter>();
        converter.TimeOfDayFormat.Returns(TimeOfDayFormat.Text);
        converter.IsReferencedChildPath(Arg.Any<PropertyPath>()).Returns(referenced);
        converter.ToStoredChildIdentifier(Arg.Any<object>(), Arg.Any<PropertyPath>()).Returns(stored);
        return converter;
    }

    static bool HoldsDate(BsonValue value) => value switch
    {
        BsonDateTime => true,
        BsonDocument document => document.Values.Any(HoldsDate),
        BsonArray array => array.Any(HoldsDate),
        _ => false
    };

    static BsonDocument Render(FilterDefinition<BsonDocument> filter) =>
        filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));
}
