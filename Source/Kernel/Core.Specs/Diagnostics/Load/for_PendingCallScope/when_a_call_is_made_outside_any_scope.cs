// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load.for_PendingCallScope;

public class when_a_call_is_made_outside_any_scope : Specification
{
    int _releases;

    void Because()
    {
        PendingCallScope.Register(() => _releases++);
        using var scope = PendingCallScope.Begin();
        scope.Abandon();
    }

    [Fact] void should_leave_the_call_to_finish_on_its_own() => _releases.ShouldEqual(0);
}
