// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_it_stays_in_its_sink : given.a_registered_read_model
{
    Task Because() => _manager.Register([Orders() with { DisplayName = "Order overview" }]);

    [Fact] void should_announce_it_once() => Announcements.ShouldEqual(1);
    [Fact] void should_not_start_any_replay() => StartedReplays.ShouldEqual(0);
}
