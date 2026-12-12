// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeEventMapping;

public class when_mapping_a_shape_event : given.a_shape_event
{
    EventToAppendToStorage _mapped = default!;
    JsonSchema? _receivedSchema;
    IExpandoObjectConverter _converter = default!;

    void Establish()
    {
        _converter = Substitute.For<IExpandoObjectConverter>();
        _converter.ToExpandoObject(Arg.Any<JsonObject>(), Arg.Any<JsonSchema>()).Returns(call =>
        {
            _receivedSchema = call.Arg<JsonSchema>();
            return Converter.ToExpandoObject(call.Arg<JsonObject>(), _receivedSchema);
        });
    }

    void Because() => _mapped = ShapeEventMapping.ToAppend(Event, Schema, _converter);

    [Fact] void should_keep_the_sequence_number() => _mapped.SequenceNumber.Value.ShouldEqual(Event.Position);
    [Fact] void should_keep_the_source_type() => _mapped.EventSourceType.Value.ShouldEqual(Event.EventSourceType);
    [Fact] void should_keep_the_source_id() => _mapped.EventSourceId.Value.ShouldEqual(Event.EventSourceId);
    [Fact] void should_keep_the_stream_type() => _mapped.EventStreamType.Value.ShouldEqual(Event.EventStreamType);
    [Fact] void should_keep_the_stream_id() => _mapped.EventStreamId.Value.ShouldEqual(Event.EventStreamId);
    [Fact] void should_keep_the_event_type() => _mapped.EventType.Id.Value.ShouldEqual(Event.EventTypeId);
    [Fact] void should_keep_the_event_generation() => _mapped.EventType.Generation.Value.ShouldEqual(Event.EventTypeGeneration);
    [Fact] void should_keep_the_correlation() => _mapped.CorrelationId.Value.ShouldEqual(Event.CorrelationId);
    [Fact] void should_have_no_causation() => _mapped.Causation.ShouldBeEmpty();
    [Fact] void should_have_no_causing_identities() => _mapped.CausedByChain.ShouldBeEmpty();
    [Fact] void should_keep_both_tags_in_order() => _mapped.Tags.Select(tag => tag.Value).SequenceEqual(Event.Tags).ShouldBeTrue();
    [Fact] void should_keep_the_timestamp() => _mapped.Occurred.ShouldEqual(Event.Occurred);
    [Fact] void should_convert_with_the_catalog_schema() => ReferenceEquals(_receivedSchema, Schema).ShouldBeTrue();
    [Fact] void should_keep_the_first_content_property() => ((IDictionary<string, object?>)_mapped.Content)["first"].ShouldEqual("one");
    [Fact] void should_keep_the_second_content_property() => ((IDictionary<string, object?>)_mapped.Content)["second"].ShouldEqual("two");
    [Fact] void should_leave_the_hash_unset() => _mapped.Hash.ShouldEqual(EventHash.NotSet);
    [Fact] void should_keep_the_subject() => _mapped.Subject!.Value.ShouldEqual(Event.Subject);
    [Fact] void should_keep_the_named_tag() => _mapped.NamedTags.Single().ShouldEqual(new NamedTag("named", "tag-value"));
}
