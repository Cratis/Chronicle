// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_woken_observer_moves_before_a_standby_takes_over() : when_an_activation_ends_before_a_standby_takes_over(DeactivationReasonCode.Migrating);
