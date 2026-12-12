// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks;

public class when_creating_for_a_namespace_of_the_application : given.branch_sinks
{
    ISinks _sinks;

    void Because() => _sinks = BranchSinks.For("tenant-a", _ => _namespaceSinks, () => _eventStore);

    [Fact] void should_use_the_sinks_of_the_namespace() => _sinks.ShouldEqual(_namespaceSinks);
}
