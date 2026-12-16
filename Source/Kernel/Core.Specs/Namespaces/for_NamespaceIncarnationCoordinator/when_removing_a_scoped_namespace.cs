// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_removing_a_scoped_namespace : Specification
{
    [Theory]
    [InlineData("tenant~qa", "tenant~#3", "tenant~#3~qa")]
    [InlineData("tenant~qa~abcdefghij", "tenant~#3", "tenant~#3~qa~abcdefghij")]
    [InlineData("tenant~qa", null, null)]
    public async Task should_record_the_physical_scope_in_the_closing_checkpoint(string scopedName, string? baseStorageName, string? expected)
    {
        EventStoreNamespaceName name = scopedName;
        EventStoreNamespaceName origin = "tenant";
        var clock = new TimerClock();
        var lifecycle = Substitute.For<INamespaceLifecycleStorage>();
        lifecycle.Get(origin).Returns(NamespaceLifecycle.Open(origin, NamespaceIncarnationId.New(), clock.GetUtcNow()) with { StorageName = baseStorageName });
        var current = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), clock.GetUtcNow());
        lifecycle.Get(name).Returns(_ => current);
        lifecycle.TryWrite(name, Arg.Any<long?>(), Arg.Any<NamespaceLifecycle>()).Returns(call =>
        {
            current = call.Arg<NamespaceLifecycle>();
            return true;
        });
        var marker = Substitute.For<INamespaceMarkerStorage>();

        // Stop at CloseMarker so the closing checkpoint remains observable.
        marker.TryClose(current.Incarnation).Returns(false);
        var coordinator = new NamespaceIncarnationCoordinator(name, lifecycle, marker, Substitute.For<INamespaceIncarnationEffects>(), clock, separateRecreatedNamespaceData: true);

        var closing = await coordinator.Remove();

        closing.StorageName.ShouldEqual(expected);
    }
}
