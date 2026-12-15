// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceDelivery.when_recording;

public class after_the_definition_changes : given.a_queue
{
    OccurrenceIngressResult _previouslyValid;
    OccurrenceIngressResult _newlyValid;

    async Task Establish()
    {
        await _queue.Record("before", "{\"value\":1}", OccurrenceKind.Application);
        await _definitions.TrySave(new(_trigger, "Trigger", "{\"type\":\"object\",\"required\":[\"name\"],\"properties\":{\"name\":{\"type\":\"string\"}}}", 5), 4);
    }

    async Task Because()
    {
        _previouslyValid = await _queue.Record("old-shape", "{\"value\":2}", OccurrenceKind.Application);
        _newlyValid = await _queue.Record("new-shape", "{\"name\":\"x\"}", OccurrenceKind.Application);
    }

    [Fact] void should_validate_against_the_changed_schema() => _previouslyValid.Status.ShouldEqual(OccurrenceIngressStatus.OccurrencePayloadInvalid);
    [Fact] void should_accept_a_payload_for_the_changed_schema() => _newlyValid.Status.ShouldEqual(OccurrenceIngressStatus.Recorded);
    [Fact] async Task should_pin_the_changed_revision() => (await _storage.Get(new(_newlyValid.Id)))!.SchemaRevision.ShouldEqual(5);
}
