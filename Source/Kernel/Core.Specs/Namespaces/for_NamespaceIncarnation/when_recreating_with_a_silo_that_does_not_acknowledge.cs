// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnation;

public class when_recreating_with_a_silo_that_does_not_acknowledge : given.an_owner
{
    readonly SiloAddress _reachable = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    readonly SiloAddress _unreachable = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2);
    readonly IManagementGrain _management = Substitute.For<IManagementGrain>();
    readonly ISiloNamespaceCaches _reachableCaches = Substitute.For<ISiloNamespaceCaches>();
    readonly ISiloNamespaceCaches _unreachableCaches = Substitute.For<ISiloNamespaceCaches>();
    readonly ILogger<NamespaceCacheRelease> _logger = Substitute.For<ILogger<NamespaceCacheRelease>>();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_wait_for_the_silo_only_if_it_is_still_active(bool isActive)
    {
        var previous = NamespaceIncarnationId.New();
        _state = NamespaceLifecycle.Open(_name, previous, _clock.GetUtcNow()) with { Status = NamespaceLifecycleStatus.Removed };
        _markerState = new(previous, false, 0);
        var active = new Dictionary<SiloAddress, SiloStatus> { [_reachable] = SiloStatus.Active };
        if (isActive) active.Add(_unreachable, SiloStatus.Active);
        _management.GetHosts(onlyActive: true).Returns(active);
        _management.GetHosts(onlyActive: false).Returns(new Dictionary<SiloAddress, SiloStatus>(active)
        {
            [_unreachable] = isActive ? SiloStatus.Active : SiloStatus.Dead
        });

        if (isActive)
        {
            await Assert.ThrowsAsync<NamespacePredecessorCachesNotReleased>(() => _owner.Ensure(_name));
            _state.Status.ShouldEqual(NamespaceLifecycleStatus.Preparing);
            _markerState.ShouldEqual(new NamespaceMarker(previous, false, 0));
            var prepared = _state.Incarnation;
            var warning = Assert.Single(_logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log) &&
                (LogLevel)call.GetArguments()[0]! == LogLevel.Warning));
            var properties = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(warning.GetArguments()[2]);
            Assert.Contains(properties, property => Equals(property.Value, _unreachable));

            _unreachableCaches.Forget(_eventStore, _name).Returns(true);
            await _owner.Wake();
            _state.Incarnation.ShouldEqual(prepared);
            await _unreachableCaches.Received(2).Forget(_eventStore, _name);
            await _reachableCaches.Received(2).Forget(_eventStore, _name);
        }
        else
        {
            await _owner.Ensure(_name);
            await _reachableCaches.Received(1).Forget(_eventStore, _name);
            await _unreachableCaches.DidNotReceive().Forget(_eventStore, _name);
        }

        _state.Status.ShouldEqual(NamespaceLifecycleStatus.Open);
    }

    protected override INamespaceCacheRelease CreateCacheRelease()
    {
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IManagementGrain>(0).Returns(_management);
        grains.GetSiloNamespaceCaches(_reachable).Returns(_reachableCaches);
        grains.GetSiloNamespaceCaches(_unreachable).Returns(_unreachableCaches);
        _reachableCaches.Forget(_eventStore, _name).Returns(true);
        _unreachableCaches.Forget(_eventStore, _name).Returns(false);
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        return new NamespaceCacheRelease(grains, _logger, _clock);
    }
}
