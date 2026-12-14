// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_cleaning_up_for_an_incarnation : given.a_namespace_remover
{
    int _progress;

    Task Because() => _remover.ExecuteForIncarnation(_eventStore, InStage(NamespaceRemovalStage.Cleanup), () => _progress++);

    [Fact] void should_report_progress_for_each_removed_observer() => _progress.ShouldEqual(2);
}
