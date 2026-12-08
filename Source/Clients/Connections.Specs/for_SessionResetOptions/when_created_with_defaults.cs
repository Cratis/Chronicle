// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetOptions;

public class when_created_with_defaults : Specification
{
    [Fact] void should_reset_on_lasting_refusal() => new SessionResetOptions().ResetOnLastingRefusal.ShouldBeTrue();
}
