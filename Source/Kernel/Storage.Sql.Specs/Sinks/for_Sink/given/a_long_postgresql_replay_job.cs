// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.given;

public abstract class a_long_postgresql_replay_job(PostgreSqlFixture fixture) : a_postgresql_read_model_with_a_long_container_name(fixture)
{
    readonly Guid _jobId = Guid.NewGuid();

    protected override int Length => 60;

    protected ReplayContext FirstSiloReplay => FirstReplay with { ReplayJobId = _jobId };

    protected ReplayContext SecondSiloReplay => FirstSiloReplay with { RevertContainerName = SecondBackup };

    protected async Task Promote(ReplayContext replay, int? count)
    {
        await _sink.BeginReplay(replay);
        if (count is int value)
        {
            await Write(value);
        }

        await _sink.EndReplay(replay);
    }

    private protected async Task<ReplayPromotion[]> RecordedPromotions()
    {
        await using var context = OpenInspectionContext();
        return await context.ReplayPromotions.Where(promotion => promotion.ContainerName == Container).ToArrayAsync();
    }
}
