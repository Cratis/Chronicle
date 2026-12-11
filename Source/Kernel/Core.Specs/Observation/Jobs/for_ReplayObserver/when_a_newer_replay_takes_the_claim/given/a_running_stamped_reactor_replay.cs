// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_a_newer_replay_takes_the_claim.given;

public class a_running_stamped_reactor_replay : for_ReplayObserver.given.a_running_reactor_replay
{
    protected override ulong? OwnershipEpoch => 6;
}
