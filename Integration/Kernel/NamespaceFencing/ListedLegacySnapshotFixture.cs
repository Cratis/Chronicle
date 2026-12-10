// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

public class ListedLegacySnapshotFixture : NamespaceFenceFixture
{
    // The shared integration host would retain the first scenario's storage provider and call filter.
    public override bool UsesPerContextMongoDBHost => true;
}
