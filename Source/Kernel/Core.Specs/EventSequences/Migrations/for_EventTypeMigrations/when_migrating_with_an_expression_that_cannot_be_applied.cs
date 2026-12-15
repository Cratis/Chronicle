// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeMigrations;

public class when_migrating_with_an_expression_that_cannot_be_applied : given.all_dependencies
{
    ILogger<EventTypeMigrations> _logger;
    JsonSchema _gen2Schema;
    JsonObject _gen2Content;

    async Task Establish()
    {
        _logger = Substitute.For<ILogger<EventTypeMigrations>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _eventTypeMigrations = new EventTypeMigrations(_storage, _expandoObjectConverter, _logger);

        _eventType = new EventType(Guid.NewGuid().ToString(), 1);
        var gen1Schema = await JsonSchema.FromJsonAsync("{}");
        _gen2Schema = await JsonSchema.FromJsonAsync("{}");

        _eventTypesStorage.GetDefinition(_eventType.Id).Returns(new EventTypeDefinition(
            _eventType.Id,
            EventTypeOwner.None,
            false,
            [
                new EventTypeGenerationDefinition(1, gen1Schema),
                new EventTypeGenerationDefinition(2, _gen2Schema)
            ],
            [
                new EventTypeMigrationDefinition(1, 2, [], new JsonObject { ["firstName"] = 1 } /* a bare number is not a JMESPath expression */, new JsonObject())
            ]));

        _expandoObjectConverter.ToExpandoObject(Arg.Any<JsonObject>(), Arg.Any<JsonSchema>()).Returns(new ExpandoObject());
    }

    Task Because() => _eventTypeMigrations.MigrateToAllGenerations(
        _eventStoreName,
        _eventType,
        _content,
        _contentAsExpandoObject,
        (content, schema, _) =>
        {
            if (schema == _gen2Schema)
            {
                _gen2Content = content;
            }
        });

    [Fact] void should_carry_the_content_over_unchanged() => _gen2Content.ToJsonString().ShouldEqual(_content.ToJsonString());

    [Fact] void should_report_the_failure() => _logger.Received(1).Log(
        LogLevel.Warning,
        Arg.Any<EventId>(),
        Arg.Any<Arg.AnyType>(),
        Arg.Any<Exception>(),
        Arg.Any<Func<Arg.AnyType, Exception?, string>>());
}
