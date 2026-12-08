// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_resetting_is_disabled : given.a_connection
{
    ConnectionId _firstId;

    protected override SessionResetOptions Options => new() { ResetOnLastingRefusal = false };

    async Task Because()
    {
        _firstId = CurrentId;
        RefuseForTwoMinutes();
        RefuseForTwoMinutes();
        await NextId();
        RefuseForTwoMinutes();
    }

    [Fact] void should_not_request_a_reset() => _resets.ShouldBeEmpty();
    [Fact] void should_warn_once_per_id() => Logs().Select(log => (log.Level, log.State.Single(arg => arg.Key == "ConnectionId").Value))
        .ShouldEqual([(LogLevel.Warning, _firstId), (LogLevel.Warning, CurrentId)]);
    [Fact] void should_count_reports_in_the_warning() => Logs().Select(log => log.State.Single(arg => arg.Key == "ReportCount").Value).ShouldEqual([3L, 3L]);
}
