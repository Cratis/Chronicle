// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_LiveDeliveryAdmission;

public class when_no_limit_is_configured : Specification
{
    LiveDeliveryAdmission _admission;
    Task[] _waits;

    void Because()
    {
        _admission = new(0);
        _waits = [.. Enumerable.Range(0, 100).Select(_ => _admission.WaitAsync(CancellationToken.None))];
    }

    [Fact] void should_not_limit_deliveries() => _admission.Limit.ShouldEqual(0);
    [Fact] void should_admit_every_delivery_immediately() => _waits.All(_ => _.IsCompletedSuccessfully).ShouldBeTrue();
    [Fact] void should_not_count_deliveries_in_progress() => _admission.InProgress.ShouldEqual(0);
}
