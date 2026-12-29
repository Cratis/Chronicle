// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine.Expressions.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

[PerFactSpecificationLifecycle]
public class and_events_have_unusable_temporal_keys : given.a_keyed_projection_pipeline
{
    public static TheoryData<string, string, string> UnusableKeys
    {
        get
        {
            var data = new TheoryData<string, string, string>();
            foreach (var shape in new[] { "scalar", "nested", "flat" })
            {
                foreach (var format in new[] { "date", "time", "date-time-offset", "duration" })
                {
                    data.Add(shape, format, "unreadable-key-value");
                    data.Add(shape, format, string.Empty);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(UnusableKeys))]
    async Task should_skip_both_events_without_writing_a_row(string shape, string format, string input)
    {
        await StartWithKey(shape, format);

        var first = await _pipeline.Handle(Event(_valueChanged, 31, "first-source", ("keyPart", input), ("group", "same"), ("value", "first")));
        var second = await _pipeline.Handle(Event(_valueChanged, 32, "second-source", ("keyPart", input), ("group", "same"), ("value", "second")));

        first.IsUnresolvable.ShouldBeTrue();
        second.IsUnresolvable.ShouldBeTrue();
        first.FailedPartitions.ShouldBeEmpty();
        second.FailedPartitions.ShouldBeEmpty();
        _sink.Collection.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("date")]
    [InlineData("time")]
    [InlineData("date-time-offset")]
    [InlineData("duration")]
    async Task should_store_a_row_under_a_converted_key(string format)
    {
        var instant = new DateTime(2026, 12, 29, 23, 4, 0, DateTimeKind.Utc);
        (object Input, object Key) values = format switch
        {
            "date" => (instant, new DateOnly(2026, 12, 29)),
            "time" => (instant, new TimeOnly(23, 4)),
            "date-time-offset" => ("2026-12-29T23:04:00-07:00", new DateTimeOffset(2026, 12, 29, 23, 4, 0, TimeSpan.FromHours(-7))),
            _ => ("01:02:03", new TimeSpan(1, 2, 3))
        };
        await StartWithKey("scalar", format);

        await Handle(_valueChanged, 31, ("keyPart", values.Input), ("value", "kept"));

        _sink.Collection.Keys.ShouldContainOnly(values.Key);
    }

    [Theory]
    [InlineData("guid", "unreadable-key-value")]
    [InlineData("guid", "")]
    [InlineData("date-time", "unreadable-key-value")]
    [InlineData("date-time", "")]
    [InlineData(null, "unreadable-key-value")]
    [InlineData(null, "")]
    async Task should_keep_raw_text_for_other_explicit_keys(string? format, string input)
    {
        await StartWithKey("scalar", format);
        var incoming = Event(_valueChanged, 31, "unrelated-source", ("keyPart", input));

        var result = await _projection.GetKeyResolverFor(_valueChanged)(_eventSequenceStorage, _sink, incoming);

        ((ResolvedKey)result).Key.Value.ShouldEqual(input);
    }

    [Theory]
    [InlineData("scalar", false)]
    [InlineData("scalar", true)]
    [InlineData("nested", false)]
    [InlineData("nested", true)]
    [InlineData("flat", false)]
    [InlineData("flat", true)]
    async Task should_keep_existing_resolution_for_missing_or_null_key_values(string shape, bool explicitNull)
    {
        await StartWithKey(shape, "date");
        var incoming = explicitNull
            ? Event(_valueChanged, 31, "unrelated-source", ("keyPart", null), ("group", "same"))
            : Event(_valueChanged, 31, "unrelated-source", ("group", "same"));
        var resolve = _projection.GetKeyResolverFor(_valueChanged);

        if (shape == "flat")
        {
            var failure = await Catch.Exception(async () => await resolve(_eventSequenceStorage, _sink, incoming));
            failure.ShouldBeOfExactType<FlatCompositeKeyPartHasNoValue>();
        }
        else
        {
            var result = (ResolvedKey)await resolve(_eventSequenceStorage, _sink, incoming);
            if (shape == "scalar")
            {
                result.Key.Value.ShouldBeNull();
            }
            else
            {
                ((IDictionary<string, object?>)result.Key.Value!)["keyPart"].ShouldBeNull();
            }
        }
    }

    [Fact]
    async Task should_warn_about_the_skipped_key_without_disclosing_the_value_or_event_source()
    {
        const string value = "unreadable-key-value";
        const string source = "unrelated-source";
        const ulong sequence = 419;
        await StartWithKey("scalar", "date");

        await _pipeline.Handle(Event(_valueChanged, sequence, source, ("keyPart", value), ("value", "not written")));

        var warnings = _factoryLogger.Entries.Concat(_pipelineLogger.Entries).Concat(_keyLogger.Entries)
            .Concat(_keyExpressionLogger.Entries).Concat(_eventValueLogger.Entries).Where(entry => entry.Level == LogLevel.Warning).ToArray();
        var fields = new[] { _readModel.Identifier.Value, _valueChanged.Id.Value, sequence.ToString(), "keyPart", nameof(String), nameof(DateOnly) };
        warnings.Any(entry => fields.All(field => entry.State.Any(pair => pair.Value?.ToString() == field))).ShouldBeTrue();
        foreach (var warning in warnings)
        {
            warning.Exception.ShouldBeNull();
            warning.Message.ShouldNotContain(value);
            warning.Message.ShouldNotContain(source);
            warning.State.Any(pair => pair.Value?.ToString()?.Contains(value) == true || pair.Value?.ToString()?.Contains(source) == true).ShouldBeFalse();
        }
    }

    async Task StartWithKey(string shape, string? format)
    {
        var part = format is null ? """{"type":"string"}""" : $$"""{"type":"string","format":"{{format}}"}""";
        var parts = $$"""
            "keyPart":{{part}},"group":{"type":"string"}
            """;
        var (key, expression) = shape switch
        {
            "nested" => ($$"""
                "id":{"type":"object","properties":{ {{parts}} } }
                """, "$composite(keyPart=keyPart,group=group)"),
            "flat" => (parts, "$flatComposite(keyPart=keyPart,group=group)"),
            _ => ($"\"id\":{part}", "keyPart")
        };
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync($$"""
            {"type":"object","properties":{ {{key}},"lastValue":{"type":"string"},"count":{"type":"integer","format":"int64"} } }
            """);
        if (shape == "flat")
        {
            // Flat composite keys refuse mappings for every event.
            _definition = _definition with { FromEvery = new(new Dictionary<PropertyPath, string>(), false) };
        }

        _definition = _definition.WithoutChildren().WithoutFrom().WithFrom(_valueChanged, _definition.From[_valueChanged] with { Key = expression });
        await Start();
    }
}
