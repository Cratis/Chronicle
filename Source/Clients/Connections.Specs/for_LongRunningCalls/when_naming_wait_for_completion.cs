// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_LongRunningCalls;

public class when_naming_wait_for_completion : Specification
{
    [Fact] void should_exempt_the_wire_method() =>
        LongRunningCalls.MethodNames.Contains("/Cratis.Chronicle.Contracts.Observation.Observers/WaitForCompletion").ShouldBeTrue();
}
