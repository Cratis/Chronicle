// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceStateAdmission;

public class when_deciding_whether_a_lifecycle_admits_grain_state
{
    [Theory]
    [InlineData(null, NamespaceRemovalStage.None, true)]
    [InlineData(NamespaceLifecycleStatus.Preparing, NamespaceRemovalStage.None, true)]
    [InlineData(NamespaceLifecycleStatus.Open, NamespaceRemovalStage.None, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.None, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.CloseMarker, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.Forget, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.Cleanup, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.SettleReactions, true)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.Cleanup, true)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.SettleReactions, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.Deactivate, false)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.Drop, false)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.VerifyDropped, false)]
    [InlineData(NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.DeleteListing, false)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.Deactivate, false)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.Drop, false)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.VerifyDropped, false)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, NamespaceRemovalStage.DeleteListing, false)]
    [InlineData(NamespaceLifecycleStatus.Removed, NamespaceRemovalStage.Complete, false)]
    public async Task should_admit_only_before_removal_drains(NamespaceLifecycleStatus? status, NamespaceRemovalStage stage, bool expected)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        var lifecycle = status is { } value
            ? NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow) with { Status = value, Stage = stage }
            : null;
        lifecycles.Get(name).Returns(lifecycle);
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.SupportsLifecycle(store).Returns(true);
        incarnations.GetStorage(store).Returns(capability);
        var admission = new NamespaceStateAdmission(incarnations);
        NamespaceIncarnationId? admitted = null;

        var error = await Catch.Exception(async () => admitted = await admission.Require(store, name));

        if (expected)
        {
            error.ShouldBeNull();
            admitted.ShouldEqual(lifecycle?.Incarnation);
        }
        else if (status is NamespaceLifecycleStatus.RecoveryRequired)
        {
            error.ShouldBeOfExactType<NamespaceRecoveryRequired>();
        }
        else
        {
            error.ShouldBeOfExactType<NamespaceClosing>();
        }
    }
}
