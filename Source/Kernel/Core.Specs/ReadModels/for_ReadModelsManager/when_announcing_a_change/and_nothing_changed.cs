// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_nothing_changed : given.a_registered_read_model
{
    Task Because() => _manager.Register([Orders()]);

    [Fact] void should_not_announce_anything() => Announcements.ShouldEqual(0);
    [Fact] void should_not_keep_a_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
