// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_the_session_is_lost;

/// <summary>
/// Every observer of a client loses the same session at the same moment and reports it on its own. Whether an
/// observer saw the session as lost or as refused, the connection is reset once.
/// </summary>
public class by_many_observers_at_once : given.a_connection
{
    protected override SessionResetOptions Options => new();

    void Because()
    {
        var id = CurrentId;
        Parallel.For(0, 200, observer =>
        {
            if (observer % 2 == 0)
            {
                _policy.ReportSessionLost(id);
            }
            else
            {
                _policy.ReportRefusal(id);
            }
        });
    }

    [Fact] void should_request_one_reset() => _resets.Count.ShouldEqual(1);
    [Fact] void should_request_it_for_the_connection_that_was_lost() => _resets[0].Id.ShouldEqual(CurrentId);
}
