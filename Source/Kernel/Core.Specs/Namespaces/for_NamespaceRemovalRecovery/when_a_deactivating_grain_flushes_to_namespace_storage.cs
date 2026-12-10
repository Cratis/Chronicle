// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemovalRecovery;

public class when_a_deactivating_grain_flushes_to_namespace_storage : given.removal_with_a_deactivation_writer
{
    void Establish() => _writerActive = true;

    Task Because() => RemoveAcrossDeactivation();

    [Fact] void should_request_deactivation_without_waiting_for_the_flush() => _deactivationRequested.ShouldBeTrue();
    [Fact] void should_keep_the_namespace_closing_at_deactivation_before_the_flush() =>
        (_beforeFlush.Status, _beforeFlush.Stage).ShouldEqual((NamespaceLifecycleStatus.Closing, NamespaceRemovalStage.Deactivate));
    [Fact] void should_not_drop_while_the_writer_is_active() => _dropsBeforeFlush.ShouldEqual(0);
    [Fact] void should_remove_the_namespace_after_the_flush() => _state.Status.ShouldEqual(NamespaceLifecycleStatus.Removed);
    [Fact] void should_not_leave_the_flushed_data_behind() => _dataExists.ShouldBeFalse();
}
