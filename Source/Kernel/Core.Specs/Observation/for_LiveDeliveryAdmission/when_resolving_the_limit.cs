// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_LiveDeliveryAdmission;

public class when_resolving_the_limit : Specification
{
    int _automaticOnFewProcessors;
    int _automaticOnManyProcessors;
    int _explicitLimit;
    int _unlimited;

    void Because()
    {
        _automaticOnFewProcessors = LiveDeliveryAdmission.ResolveLimit(null, 1);
        _automaticOnManyProcessors = LiveDeliveryAdmission.ResolveLimit(null, 16);
        _explicitLimit = LiveDeliveryAdmission.ResolveLimit(3, 16);
        _unlimited = new LiveDeliveryAdmission(LiveDeliveryAdmission.ResolveLimit(0, 16)).Limit;
    }

    [Fact] void should_not_compute_less_than_the_floor() => _automaticOnFewProcessors.ShouldEqual(LiveDeliveryAdmission.MinimumAutomaticLimit);
    [Fact] void should_scale_the_automatic_limit_with_the_processors() => _automaticOnManyProcessors.ShouldEqual(16 * LiveDeliveryAdmission.AutomaticLimitPerProcessor);
    [Fact] void should_let_an_explicit_limit_win() => _explicitLimit.ShouldEqual(3);
    [Fact] void should_treat_zero_as_unlimited() => _unlimited.ShouldEqual(0);
}
