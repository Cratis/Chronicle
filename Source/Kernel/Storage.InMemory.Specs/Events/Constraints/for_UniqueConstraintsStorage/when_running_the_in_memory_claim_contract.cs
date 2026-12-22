// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Storage.InMemory.Events.Constraints.for_UniqueConstraintsStorage;

public class when_running_the_in_memory_claim_contract : UniqueConstraintsStorageContract
{
    protected override Task<IUniqueConstraintsStorage> CreateStorage() => Task.FromResult<IUniqueConstraintsStorage>(new UniqueConstraintsStorage());
}
