// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ReplayContainerNames;

public class when_deriving_names : Specification
{
    [Fact] void should_derive_the_shadow_name() => ReplayContainerNames.ReplayFor("orders").ShouldEqual("replay-orders");
    [Fact] void should_derive_the_promoting_name() => ReplayContainerNames.PromotingFor("orders").ShouldEqual("replay-orders-promoting");
}
