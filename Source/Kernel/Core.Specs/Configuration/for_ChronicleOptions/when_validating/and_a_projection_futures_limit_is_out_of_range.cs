// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Configuration.for_ChronicleOptions.when_validating;

public class and_a_projection_futures_limit_is_out_of_range : Specification
{
    [Theory]
    [InlineData(0, 0, 0, 1, nameof(ProjectionFutures.ReadmitBatchSize))]
    [InlineData(1, -1, 0, 1, nameof(ProjectionFutures.PendingCap))]
    [InlineData(1, 0, -1, 1, nameof(ProjectionFutures.ParkAge))]
    [InlineData(1, 0, 0, 0, nameof(ProjectionFutures.ReprobeInterval))]
    [InlineData(1, 0, 0, TimeSpan.TicksPerDay + 1, nameof(ProjectionFutures.ReprobeInterval))]
    [InlineData(1, 0, 0, 1, null)]
    [InlineData(1, 0, 0, TimeSpan.TicksPerDay, null)]
    public void should_reject_only_the_limit_that_is_out_of_range(int batchSize, int cap, long parkAge, long reprobeInterval, string? member)
    {
        var options = new ChronicleOptions
        {
            ReadModels = new()
            {
                Futures = new()
                {
                    ReadmitBatchSize = batchSize,
                    PendingCap = cap,
                    ParkAge = TimeSpan.FromTicks(parkAge),
                    ReprobeInterval = TimeSpan.FromTicks(reprobeInterval)
                }
            }
        };

        var members = options.Validate(new ValidationContext(options)).SelectMany(error => error.MemberNames);

        members.Where(name => name.StartsWith("ReadModels.Futures.", StringComparison.Ordinal))
            .ShouldEqual(member is null ? [] : [$"ReadModels.Futures.{member}"]);
    }
}
