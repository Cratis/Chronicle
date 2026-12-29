// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Events.Constraints.for_ConstraintReindexObligationStorage;

public class when_saving_obligations : ConstraintReindexObligationStorageContract
{
    readonly EventStoreStorage _eventStore = new("orders", _ => Substitute.For<ISinks>(), Substitute.For<Cratis.Choreography.Storage.IJobsStorage>());

    protected override IEventStoreStorage OpenEventStore() => _eventStore;
}
