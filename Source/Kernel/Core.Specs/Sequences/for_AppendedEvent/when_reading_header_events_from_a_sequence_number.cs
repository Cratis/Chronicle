// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Events.for_PublicEventContentRedactor.given;

namespace Cratis.Chronicle.Sequences.for_AppendedEvent;

public class when_reading_header_events_from_a_sequence_number : Sequences.given.a_header_event_query
{
    IEnumerable<AppendedEvent> _result;

    async Task Because() => _result = await AppendedEvent.FromSequenceNumber(_storage, _compliance, header_events.Options, Substitute.For<ILargeReadWarnings>(), "application-store", "namespace", "system", 12);

    [Fact] void should_redact_every_content_variant() => header_events.ContainsSentinel(JsonSerializer.Serialize(_result)).ShouldBeFalse();
    [Fact] void should_keep_every_event() => _result.Count().ShouldEqual(_stored.Length);
    [Fact] void should_keep_header_names() => _result.All(@event => header_events.HasEmptyHeaders(@event.Content)).ShouldBeTrue();
    [Fact] void should_preserve_internal_values() => _stored.All(@event => header_events.ContainsSentinel(JsonSerializer.Serialize(@event))).ShouldBeTrue();
}
