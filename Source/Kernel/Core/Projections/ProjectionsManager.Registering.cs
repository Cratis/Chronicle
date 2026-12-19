// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Recommendations;

namespace Cratis.Chronicle.Projections;

public partial class ProjectionsManager
{
    static string? TryComputeRegistrationSignature(IEnumerable<ProjectionDefinition> definitions, ProjectionOwner? fullSetOwner, string? registrant, string? version)
    {
        try
        {
            return ProjectionRegistrationSignature.For(definitions, fullSetOwner, registrant, version);
        }
        catch (Exception)
        {
            // Hashing is an optimization; unhashable definitions still use ordinary registration.
            return null;
        }
    }

    static List<ProjectionDefinition> StampWithVersion(IEnumerable<ProjectionDefinition> definitions, string? version) =>
        [.. definitions.Select(definition => string.IsNullOrWhiteSpace(version) ? definition : definition with { Version = version })];

    /// <summary>
    /// Whether this exact registration just completed, with nothing since that it would have to react to.
    /// </summary>
    /// <param name="signature">The signature of the incoming registration.</param>
    /// <param name="definitions">The submitted definitions.</param>
    /// <returns>True when it can be answered without doing the work again.</returns>
    async Task<bool> IsRepeatOfRecentRegistration(string signature, IEnumerable<ProjectionDefinition> definitions)
    {
        if (_lastRegistrationSignature != signature || _registrationNamespaces is null)
        {
            return false;
        }

        if (!_pendingRevival.IsEmpty || _clock.GetUtcNow() - _lastRegistrationCompletedAt > IdenticalRegistrationWindow)
        {
            return false;
        }

        if (definitions.Any(definition => _removingProjections.Contains(definition.Identifier)))
        {
            return false;
        }

        var registeredIds = State.Projections.Select(definition => definition.Identifier).ToHashSet();
        if (definitions.Any(definition => !registeredIds.Contains(definition.Identifier)))
        {
            return false;
        }

        // A namespace added since is work the registration owes: its projections need subscribing there.
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        return _registrationNamespaces.SetEquals(namespaces);
    }

    /// <summary>
    /// Announces the definitions a registration is about to replace. Namespace passes interleave with a registration
    /// and read the stored definitions, which are only replaced once the incoming ones are set and subscribed, so an
    /// announced definition keeps such a pass from setting or subscribing what is being replaced.
    /// </summary>
    /// <param name="definitions">The incoming definitions.</param>
    void Announce(IEnumerable<ProjectionDefinition> definitions)
    {
        foreach (var definition in definitions)
        {
            _registeringDefinitions[definition.Identifier] = definition;
        }
    }

    /// <summary>
    /// Withdraws definitions from the announcement.
    /// </summary>
    /// <param name="definitions">The definitions that no longer take part in the registration.</param>
    void Withdraw(IEnumerable<ProjectionDefinition> definitions)
    {
        foreach (var definition in definitions)
        {
            _registeringDefinitions.Remove(definition.Identifier);
        }
    }

    /// <summary>
    /// Keeps only definitions that are actually being replaced announced. An unchanged re-registration compares
    /// unequal by instance, so leaving it announced would keep it dark.
    /// </summary>
    /// <param name="changed">The definitions that are being replaced.</param>
    void KeepAnnounced(IEnumerable<ProjectionDefinition> changed)
    {
        var keep = changed.Select(definition => definition.Identifier).ToHashSet();
        foreach (var identifier in _registeringDefinitions.Keys.Where(identifier => !keep.Contains(identifier)).ToArray())
        {
            _registeringDefinitions.Remove(identifier);
        }
    }

    /// <summary>
    /// Ends the announcement. A pass that skipped a definition because it was announced must not leave it
    /// unsubscribed when the announcement ends, whatever way the registration ended.
    /// </summary>
    void EndAnnouncement()
    {
        _registeringDefinitions.Clear();
        if (!_skippedWhileRegistering) return;

        _skippedWhileRegistering = false;
        ScheduleResubscribeProjectionsThatAreNotSubscribed();
    }

    async Task IgnoreOlderRegistrations(IEnumerable<ProjectionDefinition> definitions)
    {
        var unrecorded = new List<IgnoredRegistration>();
        foreach (var definition in definitions)
        {
            var stored = State.Projections.First(projection => projection.Identifier == definition.Identifier);

            // Registrations are stamped with their version, so an older one always carries it.
            logger.IgnoringOlderRegistration(definition.Identifier, definition.Version!, stored.Version!);

            // A client that keeps retrying, or several replicas of an old version, register the same ignored
            // definitions again and again. Each pair is only recommended once per activation.
            var ignored = new IgnoredRegistration(definition.Identifier, definition.Version!, stored.Version!);
            if (_recordedIgnoredRegistrations.Add(ignored))
            {
                unrecorded.Add(ignored);
            }
        }

        await AddIgnoredRegistrationRecommendations(unrecorded);
    }

    bool IsOlderThanStored(ProjectionDefinition definition, string? version) =>
        State.Projections.Any(stored => stored.Identifier == definition.Identifier && ProjectionVersions.IsOlder(version, stored.Version));

    /// <summary>
    /// Checks whether a full set is older than any stored projection it could retire. Another application sharing the
    /// event store registers its own versions, and those must not stop this application from retiring what it no
    /// longer registers.
    /// </summary>
    /// <param name="owner">The owner of the full set.</param>
    /// <param name="registrant">The registrant of the full set, if any.</param>
    /// <param name="version">The version of the full set, if any.</param>
    /// <returns>True if the full set is older than a projection it could retire.</returns>
    bool IsOlderThanAnyRetirableBy(ProjectionOwner owner, string? registrant, string? version) =>
        State.Projections.Any(stored =>
            stored.Owner == owner &&
            IsRegisteredBy(stored.Identifier, registrant) &&
            ProjectionVersions.IsOlder(version, stored.Version));

    /// <summary>
    /// Recommends, in every namespace, looking at each ignored registration. The recommendation is advisory, so it
    /// is fanned out with bounded concurrency and never fails the registration it describes. Asking one namespace at
    /// a time for each projection kept this non-reentrant grain busy for as long as it takes to make every
    /// projection times every namespace sequential calls, which starved every other registration queued behind it.
    /// </summary>
    /// <param name="ignoredRegistrations">The ignored registrations not yet recommended.</param>
    /// <returns>Awaitable task.</returns>
    async Task AddIgnoredRegistrationRecommendations(List<IgnoredRegistration> ignoredRegistrations)
    {
        if (ignoredRegistrations.Count == 0) return;

        try
        {
            var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
            using var gate = new SemaphoreSlim(IgnoredRegistrationRecommendationConcurrency);
            var additions = ignoredRegistrations
                .SelectMany(ignored => namespaces.Select(@namespace => (Ignored: ignored, Namespace: @namespace)))
                .Select(async pair =>
                {
                    await gate.WaitAsync();
                    try
                    {
                        await AddIgnoredRegistrationRecommendation(pair.Ignored, pair.Namespace);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });
            await Task.WhenAll(additions);
        }
        catch (Exception ex)
        {
            foreach (var ignored in ignoredRegistrations)
            {
                _recordedIgnoredRegistrations.Remove(ignored);
            }

            logger.FailedToRecommendIgnoredRegistrations(ex, _eventStoreName, ignoredRegistrations.Count);
        }
    }

    async Task AddIgnoredRegistrationRecommendation(IgnoredRegistration ignored, Concepts.EventStoreNamespaceName @namespace)
    {
        var (identifier, incomingVersion, storedVersion) = ignored;
        var recommendationsManager = GrainFactory.GetGrain<IRecommendationsManager>(0, new RecommendationsManagerKey(_eventStoreName, @namespace));

        // The manager deduplicates on the request, so the same projection and version pair is only ever listed once.
        await recommendationsManager.Add<IIgnoredProjectionRegistrationRecommendation, IgnoredProjectionRegistrationRequest>(
            $"Projection registration ignored: projection '{identifier}' was registered by an older client version {incomingVersion} than the stored {storedVersion}. Deploy the newer version, or set Cratis:Chronicle:SoftwareVersion (environment variable Cratis__Chronicle__SoftwareVersion) on the client to a version higher than the stored {storedVersion} to roll back deliberately.",
            new()
            {
                ProjectionId = identifier,
                IncomingVersion = incomingVersion,
                StoredVersion = storedVersion
            });
    }

    /// <summary>
    /// Records which registrant last registered each of the definitions, so a full set can later retire only what
    /// the same registrant registered. Several applications share one event store, each registering its own full set.
    /// </summary>
    /// <param name="definitions">The definitions in the registration.</param>
    /// <param name="registrant">The registrant, if the client identified itself.</param>
    /// <returns>The projections whose recorded registrant changed, with the registrant recorded before, or null if there was none.</returns>
    Dictionary<string, string?> RecordRegistrant(IEnumerable<ProjectionDefinition> definitions, string? registrant)
    {
        var changes = new Dictionary<string, string?>();
        if (string.IsNullOrEmpty(registrant)) return changes;

        var registrants = new Dictionary<string, string>(State.Registrants);
        foreach (var definition in definitions)
        {
            var found = registrants.TryGetValue(definition.Identifier.Value, out var current);
            if (found && current == registrant) continue;
            changes[definition.Identifier.Value] = found ? current : null;
            registrants[definition.Identifier.Value] = registrant;
        }

        if (changes.Count > 0) State.Registrants = registrants;
        return changes;
    }

    /// <summary>
    /// Persists the changed registrants of stored projections, so retirement by a full set survives a reactivation of the manager.
    /// </summary>
    /// <param name="changes">The projections whose recorded registrant changed, with the registrant recorded before.</param>
    /// <param name="failures">The registration failures to report to the caller.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// When the write fails, the registrants recorded before are restored, so the caller's retry sees the change again and persists it.
    /// </remarks>
    async Task PersistRegistrants(Dictionary<string, string?> changes, Dictionary<ProjectionId, Exception> failures)
    {
        if (changes.Count == 0) return;

        var stored = State.Projections.Select(definition => definition.Identifier.Value).ToHashSet();
        var registrants = changes.Keys
            .Where(identifier => stored.Contains(identifier) && State.Registrants.ContainsKey(identifier))
            .ToDictionary(identifier => new ProjectionId(identifier), identifier => State.Registrants[identifier]);
        if (registrants.Count == 0) return;

        try
        {
            await storage.GetEventStore(_eventStoreName).Projections.SetRegistrants(registrants);
        }
        catch (Exception ex)
        {
            var restored = new Dictionary<string, string>(State.Registrants);
            foreach (var (identifier, previous) in changes)
            {
                if (previous is null)
                {
                    restored.Remove(identifier);
                }
                else
                {
                    restored[identifier] = previous;
                }
            }

            State.Registrants = restored;
            foreach (var identifier in registrants.Keys)
            {
                failures.TryAdd(identifier, ex);
            }
        }
    }
}
