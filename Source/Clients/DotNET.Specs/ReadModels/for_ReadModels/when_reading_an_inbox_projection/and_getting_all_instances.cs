// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_reading_an_inbox_projection;

public class and_getting_all_instances : given.an_inbox_projection
{
    void Establish() => _services.ReadModels.GetAllInstances(Arg.Any<GetAllInstancesRequest>())
        .Returns(new GetAllInstancesResponse());

    Task Because() => _readModels.GetInstances<InboxReadModel>();

    [Fact] void should_request_all_instances_from_the_inbox_sequence() =>
        _services.ReadModels.Received(1).GetAllInstances(Arg.Is<GetAllInstancesRequest>(request => request.EventSequenceId == InboxSequence));
}
