// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resolving_the_destination;

public class and_the_sequence_is_an_inbox : given.a_built_in_event_sequence_that_is_appended_to
{
    protected override EventSequenceId SequenceId => new EventSequenceId($"{EventSequenceId.InboxPrefix}other-store");
}
