// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Tasks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_ChronicleConnection;

public class when_resolving_the_existing_public_constructor : Specification
{
    ConstructorInfo? _constructor;

    void Because() => _constructor = typeof(ChronicleConnection).GetConstructor(
    [
        typeof(ChronicleConnectionString),
        typeof(int),
        typeof(int?),
        typeof(int?),
        typeof(IConnectionLifecycle),
        typeof(ITaskFactory),
        typeof(ICorrelationIdAccessor),
        typeof(ILoggerFactory),
        typeof(CancellationToken),
        typeof(ILogger<ChronicleConnection>),
        typeof(bool),
        typeof(string),
        typeof(string),
        typeof(ITokenProvider),
        typeof(bool),
        typeof(bool),
        typeof(IChronicleServerAddressResolver),
        typeof(ILoadBalancerStrategy),
        typeof(TimeProvider)
    ]);

    [Fact] void should_find_the_constructor_by_its_original_signature() => _constructor.ShouldNotBeNull();
}
