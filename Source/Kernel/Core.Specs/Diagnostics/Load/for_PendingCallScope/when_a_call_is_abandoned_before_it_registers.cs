// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load.for_PendingCallScope;

public class when_a_call_is_abandoned_before_it_registers : Specification
{
    int _releases;

    void Because()
    {
        using var scope = PendingCallScope.Begin();
        scope.Abandon();
        PendingCallScope.Register(() => _releases++);
        scope.Abandon();
    }

    [Fact] void should_release_the_late_call_once() => _releases.ShouldEqual(1);
}
