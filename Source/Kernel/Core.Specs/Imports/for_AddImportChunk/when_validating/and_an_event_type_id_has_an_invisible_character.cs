// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Imports.for_AddImportChunk.when_validating;

public class and_an_event_type_id_has_an_invisible_character : Specification
{
    readonly CommandScenario<AddImportChunk> _scenario = ChronicleCommandScenario.For<AddImportChunk>();

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _scenario.Services.AddSingleton(storage);
    }

    [Theory]
    [InlineData("client-event", true)]
    [InlineData("client event", true)]
    [InlineData("client-event\u00AD", false)]
    [InlineData("client\u200B-event", false)]
    [InlineData("client\u00A0event", false)]
    public async Task should_only_accept_ids_with_printable_characters(string id, bool valid)
    {
        var chunk = new AddImportChunk("some-event-store", "Default", ImportId.New(), 0, 0, [new("source", "Default", "All", "Default", new Sequences.EventType(id, 1, false), "{}")]);
        var result = await _scenario.Validate(chunk);
        result.IsValid.ShouldEqual(valid);
    }
}
