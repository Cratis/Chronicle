// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_reading_an_inbox_projection;

public class and_getting_an_instance_by_id : given.an_inbox_projection
{
    void Establish() => _services.ReadModels.GetInstanceByKey(Arg.Any<GetInstanceByKeyRequest>())
        .Returns(new GetInstanceByKeyResponse { ReadModel = "null" });

    Task Because() => _readModels.GetInstanceById<InboxReadModel>(_key);

    [Fact] void should_request_the_instance_from_the_inbox_sequence() =>
        _services.ReadModels.Received(1).GetInstanceByKey(Arg.Is<GetInstanceByKeyRequest>(request => request.EventSequenceId == InboxSequence));
}
