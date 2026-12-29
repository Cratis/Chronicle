// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance.given;

public class alternating_preserves_and_reads : a_running_inventory
{
    protected async Task Alternate()
    {
        var callers = new List<Task> { _running };
        foreach (var store in _stores.Skip(1))
        {
            callers.Add(_provenance.Preserve(store));
            callers.Add(_provenance.EnsureReadable(store, EventStoreNamespaceName.Default, _model));
        }

        _release.SetResult();
        await Finish(callers);
    }
}
