// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.Statistics.for_EventTypeStatisticsProjection.given;

/// <summary>Serializes the upgrade scenarios with collections sharing the process-wide client artifacts provider.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class StatisticsUpgradeCollection : ICollectionFixture<StatisticsUpgradeFixture>
{
    /// <summary>The collection name.</summary>
    public const string Name = "Statistics upgrade";
}
