// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Federation.given;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.Core.Internal;

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation.given;

public class active_grains : Specification
{
    protected static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(1);
    protected static readonly TimeSpan _waitTimeout = TimeSpan.FromSeconds(30);
    protected IManagementGrain _management;
    protected DetailedGrainStatistic[] _inventory;
    protected IGrainManagementExtension _matchingGrain;
    protected IGrainManagementExtension _otherGrain;
    protected NamespaceGrainDeactivation _deactivation;
    protected TimerClock _clock;
    protected IGrainFactory _grainFactory;

    void Establish()
    {
        var matchingId = GrainId.Create("eventsequence", new EventSequenceKey("event-log", "store", "tenant"));
        var otherId = GrainId.Create("eventsequence", new EventSequenceKey("event-log", "store", "another-tenant"));
        _inventory = [new() { GrainId = matchingId }, new() { GrainId = otherId }];

        _grainFactory = Substitute.For<IGrainFactory>();
        _management = Substitute.For<IManagementGrain>();
        _matchingGrain = Substitute.For<IGrainManagementExtension>();
        _otherGrain = Substitute.For<IGrainManagementExtension>();
        _grainFactory.GetGrain<IManagementGrain>(0).Returns(_management);
        _grainFactory.GetGrain<IGrainManagementExtension>(matchingId).Returns(_matchingGrain);
        _grainFactory.GetGrain<IGrainManagementExtension>(otherId).Returns(_otherGrain);

        _clock = new TimerClock();
        _deactivation = new NamespaceGrainDeactivation(_grainFactory, NullLogger<NamespaceGrainDeactivation>.Instance, _clock)
        {
            PollInterval = _pollInterval,
            WaitTimeout = _waitTimeout
        };
    }
}
