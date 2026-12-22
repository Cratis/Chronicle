// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Setup.Serialization.for_AppendedEventSerializer.when_serializing;

public class and_history_was_withheld : given.a_serializer_for_appended_events
{
    AppendedEvent _result;

    void Establish() => SchemaLookupReturns();

    void Because() => _result = _serializer.Deserialize<AppendedEvent>(Serialize(AnEvent() with { HistoryWithheld = true }));

    [Fact] void should_keep_that_history_was_withheld() => _result.HistoryWithheld.ShouldBeTrue();
}
