// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_CalibrationClientLog;

/// <summary>
/// Specifies that a client log keeps the connection story and only warnings from everything else.
/// </summary>
public class when_filtering_client_log_entries : Specification
{
    [Theory]
    [InlineData("Cratis.Chronicle.Connections.ChronicleConnection", LogLevel.Information, true)]
    [InlineData("Cratis.Chronicle.Connections.ConnectionWatchdog", LogLevel.Warning, true)]
    [InlineData("Cratis.Chronicle.Connections.ChronicleConnection", LogLevel.Debug, false)]
    [InlineData("Cratis.Chronicle.Reactors.Reactors", LogLevel.Information, false)]
    [InlineData("Cratis.Chronicle.Reactors.Reactors", LogLevel.Warning, true)]
    [InlineData("Cratis.Chronicle.Connections.ChronicleConnection", LogLevel.None, false)]
    void should_keep_only_the_expected_entries(string category, LogLevel level, bool kept) =>
        CalibrationClientLog.Keeps(category, level).ShouldEqual(kept);
}
