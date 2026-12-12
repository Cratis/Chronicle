// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Seeding;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespacesReactor;

public class when_a_rehearsal_is_added : Specification
{
    NamespacesReactor _reactor;
    IGrainFactory _grainFactory;

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _reactor = new(_grainFactory, Substitute.For<IPatternCapture>(), AdmittedNamespaces.All(), NullLogger<NamespacesReactor>.Instance);
    }

    async Task Because() => await _reactor.Added(new NamespaceAdded("some-store", "some-namespace~staging"), null!);

    [Fact] void should_not_seed_it_again() => _grainFactory.DidNotReceive().GetGrain<IResultAwareEventSeeding>(Arg.Any<string>(), Arg.Any<string>());
}
