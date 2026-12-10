// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[CollectionDefinition(Name)]
public class ListedLegacySnapshotCollection : ICollectionFixture<ListedLegacySnapshotFixture>
{
    public const string Name = "ListedLegacyNamespaceFence";
}
