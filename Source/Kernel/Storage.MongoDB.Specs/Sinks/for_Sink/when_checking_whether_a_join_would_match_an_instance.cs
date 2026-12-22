// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_checking_whether_a_join_would_match_an_instance : given.a_sink_observing_a_container
{
    record Model(string Id, Guid LinkId, bool Active);

    static readonly Guid _linkId = Guid.NewGuid();
    ExpandoObject _instance;

    void Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = JsonSchema.FromType<Model>();
        var formats = new TypeFormats();
        var expandoObjectConverter = new ExpandoObjectConverter(formats);
        _converter = new MongoDBConverter(expandoObjectConverter, formats, _readModel, Substitute.For<Microsoft.Extensions.Logging.ILogger<MongoDBConverter>>());
        _sink = new Sink(_readModel, _converter, _collections, _changesetConverter, expandoObjectConverter, _changeStreams);
        _instance = new ExpandoObject();
        ((IDictionary<string, object?>)_instance)["linkId"] = _linkId;
        ((IDictionary<string, object?>)_instance)["active"] = true;
    }

    [Fact] async Task should_match_a_value_converted_to_the_stored_type() => (await WouldMatch("linkId", _linkId.ToString())).ShouldBeTrue();
    [Fact] async Task should_not_match_another_value() => (await WouldMatch("linkId", Guid.NewGuid().ToString())).ShouldBeFalse();
    [Fact] async Task should_not_match_a_boolean_with_its_text() => (await WouldMatch("active", "True")).ShouldBeFalse();

    Task<bool> WouldMatch(string property, string value) =>
        _sink.WouldMatchJoin(new PropertyPath(property), value, new Key("a", ArrayIndexers.NoIndexers), _instance);
}
