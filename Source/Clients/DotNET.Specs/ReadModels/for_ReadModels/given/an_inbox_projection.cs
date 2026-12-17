// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.given;

public class an_inbox_projection : all_dependencies
{
    protected const string InboxSequence = "inbox-other";
    protected static readonly ReadModelKey _key = "test-key";

    void Establish()
    {
        var readModelType = typeof(InboxReadModel);
        _projections.HasFor(readModelType).Returns(true);
        _projections.HasFor<InboxReadModel>().Returns(true);
        ((IKnowProjectionEventSequences)_projections).GetEventSequenceIdForModel(readModelType).Returns((EventSequenceId)InboxSequence);
    }

    protected record InboxReadModel(string Name);
}
