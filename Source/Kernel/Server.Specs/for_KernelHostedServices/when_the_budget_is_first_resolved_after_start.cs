// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.for_KernelHostedServices;

public class when_the_budget_is_first_resolved_after_start : given.a_silo_with_memory_metrics
{
    readonly List<Instrument> _publications = [];
    Instrument[] _processInstrumentsAtStartup;

    async Task Because()
    {
        using var listener = ListenForMemoryInstruments(_publications);
        listener.Start();

        await StartSilo();
        _processInstrumentsAtStartup = [.. _publications];
        _provider.GetRequiredService<IMemoryBudget>();
    }

    [Fact]
    void should_not_publish_another_set_of_process_instruments() =>
        _publications.Where(instrument => !instrument.Name.StartsWith(BudgetPrefix, StringComparison.Ordinal))
            .SequenceEqual(_processInstrumentsAtStartup, ReferenceEqualityComparer.Instance).ShouldBeTrue();

    [Fact]
    void should_publish_the_budget_instruments() =>
        _publications.Select(instrument => instrument.Name).Where(name => name.StartsWith(BudgetPrefix, StringComparison.Ordinal)).Order()
            .ShouldEqual(new[] { "capacity", "overcommitted", "queued", "reserved", "wait_time", "waiting" }.Select(suffix => BudgetPrefix + suffix));
}
