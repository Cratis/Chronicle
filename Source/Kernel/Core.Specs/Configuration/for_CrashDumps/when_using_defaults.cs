// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Configuration.for_CrashDumps;

public class when_using_defaults : Specification
{
    ChronicleOptions _options;

    void Because() => _options = new();

    [Fact] void should_leave_retention_off() => _options.CrashDumps.Retain.ShouldEqual(0);
}
