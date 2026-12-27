// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Reactors;
using FormerlyKnownAsAttribute = Cratis.Chronicle.Observation.FormerlyKnownAsAttribute;

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// Finds declared observer renames and likely renames or moves from their names and kinds.
/// </summary>
internal static class ObserverIdentityDrift
{
    /// <summary>
    /// Finds newly discovered observers matching former or undeclared stored identities.
    /// </summary>
    /// <param name="observers">The stored observers.</param>
    /// <param name="current">The current artifacts.</param>
    /// <returns>The candidate identity changes.</returns>
    internal static IEnumerable<ArtifactIdentityDrift> Find(IEnumerable<ObserverInformation> observers, DiscoveryReport current) =>
        FindCandidates(observers, current).Select(_ => _.Finding);

    /// <summary>
    /// Finds exact declarations first, followed by name matches that reuse neither side of a declared pair.
    /// </summary>
    /// <param name="observers">The stored observers.</param>
    /// <param name="current">The current artifacts.</param>
    /// <returns>The candidates and their corresponding snapshot rows.</returns>
    internal static IEnumerable<(ArtifactIdentityDrift Finding, ObserverInformation Former, ObserverStartPolicy? StartPolicy)> FindCandidates(
        IEnumerable<ObserverInformation> observers,
        DiscoveryReport current)
    {
        var snapshot = observers.ToArray();
        var byId = snapshot.ToLookup(_ => _.Id, StringComparer.Ordinal);
        var exact = FindDeclared(byId, current).DistinctBy(_ => _.Finding).ToArray();
        var pairedCurrent = exact.Select(_ => _.Finding.CurrentId).ToHashSet(StringComparer.Ordinal);
        var pairedFormer = exact.Select(_ => _.Finding.PreviousId).ToHashSet(StringComparer.Ordinal);
        var storedIds = snapshot.ToLookup(_ => KindOf(_.Type), _ => _.Id);
        var declaredIds = current.Artifacts.ToLookup(_ => _.Kind, _ => _.Id);

        var heuristic = current.Artifacts.Where(_ => IsObserver(_.Kind) && !pairedCurrent.Contains(_.Id) && !storedIds[_.Kind].Contains(_.Id, StringComparer.Ordinal))
            .SelectMany(artifact => snapshot.Where(observer =>
                !pairedFormer.Contains(observer.Id) &&
                !declaredIds[artifact.Kind].Contains(observer.Id, StringComparer.Ordinal) &&
                KindOf(observer.Type) == artifact.Kind &&
                (artifact.Kind == ArtifactKind.Projection || observer.Owner != ObserverOwner.Kernel) &&
                ArtifactIdNames.CandidateNamesOf(artifact).Contains(ArtifactIdNames.NameSegmentOf(observer.Id), StringComparer.Ordinal))
                .Select(observer => (new ArtifactIdentityDrift(artifact.Kind, observer.Id, artifact.Id), byId[observer.Id].First(), (ObserverStartPolicy?)null)))
            .DistinctBy(_ => _.Item1);

        return exact.Concat(heuristic);
    }

    static IEnumerable<(ArtifactIdentityDrift Finding, ObserverInformation Former, ObserverStartPolicy? StartPolicy)> FindDeclared(
        ILookup<string, ObserverInformation> byId,
        DiscoveryReport current) =>
        current.Artifacts.Where(_ => IsReactorOrReducer(_.Kind) && !byId.Contains(_.Id))
            .SelectMany(artifact => FormerIds(artifact.ClrType)
                .Select(id => byId[id].FirstOrDefault(_ => KindOf(_.Type) == artifact.Kind && _.Owner != ObserverOwner.Kernel))
                .OfType<ObserverInformation>()
                .Select(former => (new ArtifactIdentityDrift(artifact.Kind, former.Id, artifact.Id), former, (ObserverStartPolicy?)StartPolicyFor(artifact))));

    static IEnumerable<string> FormerIds(Type? type) => type is null
        ? []
        : type.GetCustomAttributes<FormerlyKnownAsAttribute>(inherit: false)
            .Select(_ => _.Id.Value)
            .Where(_ => !string.IsNullOrWhiteSpace(_))
            .Distinct(StringComparer.Ordinal);

    static ObserverStartPolicy StartPolicyFor(DiscoveredArtifact artifact) =>
        artifact.Kind == ArtifactKind.Reactor && artifact.ClrType!.IsDefined(typeof(StartAtTailAttribute), inherit: false)
            ? ObserverStartPolicy.AfterTail
            : ObserverStartPolicy.FromSequenceStart;

    static bool IsReactorOrReducer(ArtifactKind kind) => kind is ArtifactKind.Reactor or ArtifactKind.Reducer;

    static bool IsObserver(ArtifactKind kind) => kind is ArtifactKind.Reactor or ArtifactKind.Reducer or ArtifactKind.Projection;

    static ArtifactKind? KindOf(ObserverType type) => type switch
    {
        ObserverType.Reactor => ArtifactKind.Reactor,
        ObserverType.Reducer => ArtifactKind.Reducer,
        ObserverType.Projection => ArtifactKind.Projection,
        _ => null
    };
}
