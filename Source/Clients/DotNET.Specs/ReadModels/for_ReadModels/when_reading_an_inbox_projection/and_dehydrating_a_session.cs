// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_reading_an_inbox_projection;

public class and_dehydrating_a_session : given.an_inbox_projection
{
    Task Because() => _readModels.DehydrateSession(ReadModelSessionId.New(), typeof(InboxReadModel), _key);

    [Fact] void should_request_session_dehydration_on_the_inbox_sequence() =>
        _services.ReadModels.Received(1).DehydrateSession(Arg.Is<DehydrateSessionRequest>(request => request.EventSequenceId == InboxSequence));
}
