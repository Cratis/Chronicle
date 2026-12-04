// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.given;

public class a_connection_after_a_brief_refusal : a_connection
{
    protected override SessionResetOptions Options => new() { InitialInterval = TimeSpan.FromMinutes(25) };

    async Task Establish()
    {
        _policy.ReportSessionLost(CurrentId);
        await NextId();
        _clock.Advance(TimeSpan.FromMinutes(1));
        _policy.ReportRefusal(CurrentId);
    }
}
