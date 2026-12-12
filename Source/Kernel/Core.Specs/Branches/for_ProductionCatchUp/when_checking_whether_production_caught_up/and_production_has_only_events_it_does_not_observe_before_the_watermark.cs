// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_ProductionCatchUp.when_checking_whether_production_caught_up;

public class and_production_has_only_events_it_does_not_observe_before_the_watermark : given.a_rehearsal_observer
{
    bool _caughtUp;

    void Establish()
    {
        _productionState = _productionState with { NextEventSequenceNumber = 5UL };
        _nextObservedInProduction = 12UL;
    }

    async Task Because() => _caughtUp = await ProductionCatchUp.HasCaughtUp(_grainFactory, _storage, _key, "order-1", 8UL);

    [Fact] void should_have_caught_up() => _caughtUp.ShouldBeTrue();
}
