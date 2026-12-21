// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Compares a collected snapshot against the durability invariants.
/// </summary>
internal static class Verdict
{
    /// <summary>
    /// Evaluates the snapshot without accessing infrastructure.
    /// </summary>
    /// <param name="input">The collected observations.</param>
    /// <returns>Violation counts and diagnostics.</returns>
    public static VerdictResult Compare(VerdictInput input)
    {
        var byId = input.Events.GroupBy(item => item.Id).ToDictionary(group => group.Key, group => group.Count());
        var lost = input.Ledger.Count(item => item.Status == "acked" && !byId.ContainsKey(item.Id));
        var duplicates = byId.Values.Sum(count => count - 1);
        var tail = input.Events.Count == 0 ? 0 : input.Events.Max(item => item.Sequence);
        var behind = input.ExpectedObservers.Count(id => !input.Observers.Any(observer => observer.Id == id && HasCaughtUp(observer, tail)));
        var violations = HealthViolations(input, byId);
        var reactorDuplicates = input.SideLedger.GroupBy(id => id).Sum(group => Math.Max(0, group.Count() - 1));
        var result = new VerdictResult(lost, duplicates, Gaps(input.Events), behind, ModelMismatches(input.Events, input.Projections), ModelMismatches(input.Events, input.Reductions), input.FailedPartitions, reactorDuplicates, violations)
        {
            ExpectedFencingRecoveries = input.KernelExits.Count(exit => exit.ExpectedFencing)
        };
        return ScoreRecovery(input, result, LivenessViolations(input, byId));
    }

    static bool HasCaughtUp(ObserverValue observer, ulong tail)
    {
        var position = new EventSequenceNumber(observer.LastHandled);
        if (!position.IsActualValue) return false;
        return observer.Active && observer.LastHandled >= tail;
    }

    static List<string> HealthViolations(VerdictInput input, Dictionary<string, int> byId)
    {
        var result = new List<string>();
        WorkloadViolations(input, result);
        LedgerViolations(input, byId, result);
        if (input.KernelExits.Any(exit => !exit.ExpectedFencing)) result.Add("Unexpected or unrestored kernel exit.");
        if (input.SideLedger.Except(byId.Keys).Any()) result.Add("Reactor side-ledger has unknown events.");
        if (input.Events.Select(item => item.Sequence).Distinct().Count() != input.Events.Count) result.Add("Repeated sequence numbers.");
        if (input.ExpectedStateDocuments != input.ExpectedObservers.Count) result.Add("Missing or repeated kernel observer state documents.");
        return result;
    }

    static List<string> LivenessViolations(VerdictInput input, Dictionary<string, int> byId)
    {
        var result = new List<string>();
        if (byId.Keys.Except(input.SideLedger).Any()) result.Add("Reactor side-ledger missing events.");
        if (input.InFlightPartitions != 0) result.Add($"In-flight partitions: {input.InFlightPartitions}");
        if (input.PendingJobs != 0) result.Add($"Pending jobs: {input.PendingJobs}");
        return result;
    }

    static VerdictResult ScoreRecovery(VerdictInput input, VerdictResult result, IReadOnlyList<string> liveness)
    {
        // A persisted reminder may keep ticking after its first due time. Only defer a verdict if recovery
        // has not reached that first opportunity (or if a delivery is still fenced).
        var pending = input.RecoveryDeadlines.Where(deadline => deadline.EligibleAt > input.SettleCutoff).Distinct().OrderBy(deadline => deadline.EligibleAt).ToArray();
        if (!input.Settled && pending.Length != 0)
        {
            var deadlines = string.Join(", ", pending.Select(deadline => $"{deadline.Kind} {deadline.EligibleAt:O}"));
            return result with
            {
                InconclusiveReason = $"Recovery not yet eligible at the settle deadline: {deadlines}.",
                PendingRecovery = pending,
                UnresolvedLiveness = liveness
            };
        }

        result = result with { Violations = [..result.Violations, ..liveness] };
        return !input.Settled && !result.HasFindings
            ? result with { InconclusiveReason = "Final snapshot has no durability or liveness findings, but three stable durable-position samples were not observed before the settle deadline." }
            : result;
    }

    static void WorkloadViolations(VerdictInput input, List<string> result)
    {
        if (input.Events.Count == 0) result.Add("No events observed; refusing a vacuous clean verdict.");
        if (!input.Ledger.Any(item => item.Status == "acked")) result.Add("No acknowledged appends.");
    }

    static void LedgerViolations(VerdictInput input, Dictionary<string, int> byId, List<string> result)
    {
        var intentions = input.Ledger.ToDictionary(item => item.Id);
        if (byId.Keys.Except(intentions.Keys).Any()) result.Add("Events without ledger intentions.");
        var failed = input.Ledger.Where(item => item.Status == "failed" || item.Status == "rejected");
        if (failed.Any(item => byId.ContainsKey(item.Id))) result.Add("Definitively failed append present in event log.");
        if (input.Ledger.Any(item => item.Status == "conflict")) result.Add("Idempotency conflict for a durable intention.");
        var known = input.Events.Where(item => intentions.ContainsKey(item.Id));
        if (known.Any(item => item.Source != intentions[item.Id].Source || item.Payload != intentions[item.Id].Payload)) result.Add("Event content differs from its durable intention.");
    }

    static int Gaps(IReadOnlyList<ObservedEvent> events)
    {
        var sequences = events.Select(item => item.Sequence).Distinct().Order().ToArray();
        var gaps = 0;
        ulong next = 0;
        foreach (var sequence in sequences)
        {
            if (sequence != next) gaps++;
            next = sequence + 1;
        }
        return gaps;
    }

    static int ModelMismatches(IReadOnlyList<ObservedEvent> events, IReadOnlyList<ModelValue> models) => events
        .GroupBy(item => item.Source)
        .Count(group => !models.Any(model => model.Source == group.Key && model.Count == group.Count() && model.Sum == group.Sum(item => item.Payload)));
}
