// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Imports;
using Cratis.Chronicle.Reactors;
using context = Cratis.Chronicle.Integration.for_Imports.when_importing.and_ordinary_appends_interleave.context;

namespace Cratis.Chronicle.Integration.for_Imports.when_importing;

[Collection(ChronicleCollection.Name)]
public class and_ordinary_appends_interleave(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : Specification<ChronicleFixture>(chronicleFixture)
    {
        /// <summary>
        /// Enough events for many chunks without overwhelming stores that catch up a partition at a time, as SQL Server does.
        /// </summary>
        public const int NumberOfEvents = 6000;

        public const int OrdinaryAppends = 3;

        public override IEnumerable<Type> EventTypes => [typeof(CustomerImported)];
        public override IEnumerable<Type> Reactors => [typeof(ImportedCustomersReactor)];

        public ImportResult Result;
        public IImmutableList<AppendedEvent> All;

        async Task Because()
        {
            var started = Stopwatch.StartNew();
            ImportedCustomersReactor.Handled.Clear();
            await EventStore.Reactors.WaitTillActive<ImportedCustomersReactor>();
            await using var import = await EventStore.EventLog.BeginImport(new ImportOptions { MaxEventsPerChunk = 200, WaitForCommit = false });
            await import.Add(Customers.Stream("interleaved", NumberOfEvents));
            await CompleteWhileAppending(import);
            Result = await import.Complete();
            var committedAfter = started.Elapsed;
            All = await EventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
            var tail = All[^1].Context.SequenceNumber;
            try
            {
                await EventStore.Reactors.WaitTillReachesEventSequenceNumber<ImportedCustomersReactor>(tail, TimeSpan.FromMinutes(5));
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine(await KernelProblems());
                throw new ReactorDidNotReachTheTail(tail, await EventStore.Reactors.GetStateFor<ImportedCustomersReactor>(), ImportedCustomersReactor.Handled.Count, committedAfter, started.Elapsed);
            }
        }

        async Task CompleteWhileAppending(IEventImport import)
        {
            using (ChronicleFixture.HoldImportCommit())
            {
                await import.Complete();
                await import.WaitForCommitCheckpoint(TimeSpan.FromSeconds(60));

                for (var index = 0; index < OrdinaryAppends; index++)
                {
                    var name = $"ordinary-{index}";
                    var result = await EventStore.EventLog.Append(name, new CustomerImported(name));
                    if (!result.IsSuccess) throw new InvalidOperationException($"Ordinary append '{name}' failed: {string.Join(", ", result.Errors)}");
                }
            }

            await import.WaitTill(ImportProgressWaits.IsTerminal, TimeSpan.FromSeconds(120));
        }

        /// <summary>
        /// Gets what went wrong in the kernel and what the reactor's observer did, keeping only the end since the kernel logs at debug level.
        /// </summary>
        /// <returns>The kept kernel log lines.</returns>
        async Task<string> KernelProblems()
        {
            if (ChronicleFixture is not ChronicleConfigurableFixture configurable) return "(fixture is not configurable; no kernel logs)";
            var lines = (await configurable.GetOutOfProcessKernelLogs()).Split('\n');
            var kept = lines
                .Select((line, index) => (line, index))
                .Where(_ => _.line.Contains("fail:") || _.line.Contains("crit:") || _.line.Contains("warn:") || _.line.Contains("imported-customers"))
                .SelectMany(_ => lines.Skip(_.index).Take(3))
                .TakeLast(600);
            return $"===== kernel problems and reactor activity =====\n{string.Join('\n', kept)}";
        }

        /// <summary>
        /// Describes each event delivered more than once, with every position it was delivered at, so a failure says which deliveries overlapped.
        /// </summary>
        /// <returns>The duplicates, or an empty string when there are none.</returns>
        public string DescribeDuplicates() => string.Join(
            "; ",
            ImportedCustomersReactor.Handled
                .Select((handled, position) => (handled.Name, handled.SequenceNumber, Position: position))
                .GroupBy(_ => _.SequenceNumber)
                .Where(_ => _.Count() > 1)
                .Select(_ => $"{_.Key} {_.First().Name} at {string.Join(',', _.Select(delivery => delivery.Position))}"));

        /// <summary>
        /// Gets how many imported events were stored between the first and the last ordinary append. Anything but zero means the commit was not held.
        /// </summary>
        /// <returns>The number of imported events.</returns>
        public int CountImportedBetweenOrdinaryAppends() =>
            All.SkipWhile(IsImported).Reverse().SkipWhile(IsImported).Count(IsImported);

        public bool IsImported(AppendedEvent @event) => ((CustomerImported)@event.Content).Name.StartsWith("interleaved-", StringComparison.Ordinal);
    }

    [Fact] void should_complete_the_import() => Context.Result.State.ShouldEqual(ImportState.Completed);
    [Fact] void should_keep_every_ordinary_append() => Context.All.Count(_ => ((CustomerImported)_.Content).Name.StartsWith("ordinary-", StringComparison.Ordinal)).ShouldEqual(context.OrdinaryAppends);
    [Fact] void should_keep_every_imported_event() => Context.All.Count(Context.IsImported).ShouldEqual(context.NumberOfEvents);
    [Fact] void should_have_ordinary_appends_between_imported_events() => Context.All.SkipWhile(_ => !Context.IsImported(_)).Reverse().SkipWhile(_ => !Context.IsImported(_)).Any(_ => !Context.IsImported(_)).ShouldBeTrue();
    [Fact] void should_hold_the_commit_during_the_ordinary_appends() => Context.CountImportedBetweenOrdinaryAppends().ShouldEqual(0);
    [Fact] void should_deliver_every_event_to_the_observer_exactly_once() => Context.DescribeDuplicates().ShouldEqual(string.Empty);
    [Fact] void should_deliver_every_event_to_the_observer() => ImportedCustomersReactor.Handled.Count.ShouldEqual(Context.All.Count);
}
