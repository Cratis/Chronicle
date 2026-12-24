// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.given;

[CollectionDefinition(Name)]
public class OwnerlessReplayCollection : ICollectionFixture<OwnerlessReplayFixture>
{
    public const string Name = "Chronicle Ownerless Partition Replay";
}
