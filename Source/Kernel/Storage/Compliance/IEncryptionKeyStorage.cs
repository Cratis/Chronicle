// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Compliance;

/// <summary>
/// Defines a store for holding <see cref="EncryptionKey">encryption keys</see>.
/// </summary>
public interface IEncryptionKeyStorage
{
    /// <summary>
    /// Gets the atomic guarantees offered by this store, independently of durability (C6).
    /// </summary>
    EncryptionKeyFenceGuarantees FenceGuarantees => EncryptionKeyFenceGuarantees.None;

    /// <summary>Gets the non-sensitive capability diagnostics for every member.</summary>
    IReadOnlyList<EncryptionKeyStorageCapability> Capabilities => [new(GetType().Name, FenceGuarantees)];

    /// <summary>
    /// Gets a value indicating whether this store keeps internal secrets in a custody that someone who can read the event store
    /// databases cannot read, so that the secret is not stored beside what it protects.
    /// </summary>
    /// <remarks>
    /// False by default. A store that persists internal secrets in the same database as the data they protect (MongoDB, SQL) must keep
    /// it false, and a consumer that needs a key that is genuinely out of reach of a database reader must then be given one by the
    /// operator instead.
    /// </remarks>
    bool KeepsInternalSecretsOutsideTheEventStoreDatabases => false;

    /// <summary>Observe each authority freshly and open a successor only after every request is confirmed.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <returns>Awaitable authorization.</returns>
    /// <exception cref="EncryptionKeyFenceChanged">An erasure is still pending.</exception>
    async Task AuthorizeConfirmedSuccessorFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier)
    {
        if (await GetFenceFor(eventStore, eventStoreNamespace, identifier) is { NewKeyAllowed: false } observed)
        {
            if (observed.Requests?.Any(_ => !_.Confirmed) == true) throw new EncryptionKeyFenceChanged(identifier);
            await AllowNewKeyFor(eventStore, eventStoreNamespace, identifier, observed.Version, observed.Lifecycle);
        }
    }

    /// <summary>Archive confirmed requests before removing them with a Version-conditioned write.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="retain">The maximum number of confirmed inline requests to retain.</param>
    /// <returns>Awaitable compaction.</returns>
    Task CompactErasureRequestsFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, int retain = 32) =>
        Task.CompletedTask;

    /// <summary>Read an inline or archived request without changing its immutable boundary.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="requestId">The retry identity.</param>
    /// <returns>The recorded request, or null.</returns>
    async Task<EncryptionKeyErasureRequest?> GetErasureRequestFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, string requestId) =>
        (await GetFenceFor(eventStore, eventStoreNamespace, identifier))?.Requests?.SingleOrDefault(_ => _.RequestId == requestId);

    /// <summary>
    /// Get the current fence, including an empty guard created before the first save.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <returns>The fence, or <see langword="null"/> when none exists.</returns>
    /// <remarks>
    /// Guard existence is not evidence of erasure. Legacy readers must use
    /// <see cref="GetErasureFor"/>, which returns only recorded erasures.
    /// Providers without empty guards retain their legacy erasure-read behavior.
    /// </remarks>
    Task<EncryptionKeyErasure?> GetFenceFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        GetErasureFor(eventStore, eventStoreNamespace, identifier);

    /// <summary>
    /// Probe for any stored key material, guard or erasure at the exact address without initializing storage.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace as stored.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <returns>True if state exists; false only if it is absent. Errors that prevent determining absence must propagate.</returns>
    /// <remarks>Override if either read initializes storage or can hide material that has no readable guard.</remarks>
    async Task<bool> HasKeyStateFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        await GetFenceFor(eventStore, eventStoreNamespace, identifier) is not null ||
        await HasFor(eventStore, eventStoreNamespace, identifier);

    /// <summary>
    /// Record an immutable, retry-safe erasure boundary (C1, C4).
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="request">The request identity and optional observed lifecycle. Boundaries are assigned on first application.</param>
    /// <returns>Async task.</returns>
    /// <remarks>
    /// Fence writes merge floors and fingerprints, close provisioning, and increment Version. Request ids are never
    /// evicted; the inline limit is 1024. Unknown write outcomes propagate without blind retries (C5).
    /// Stores that have not adopted this protocol retain their existing behavior through the legacy member.
    /// </remarks>
    Task RecordErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyErasureRequest request) =>
        RecordErasureFor(eventStore, eventStoreNamespace, identifier);

    /// <summary>
    /// Sweep only the recorded request boundary, including staged rows, never a successor lifecycle (C4).
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="requestId">The recorded request identity.</param>
    /// <returns>Async task.</returns>
    /// <exception cref="EncryptionKeyErasureNotSupported">The store has not adopted request-bounded erasure.</exception>
    Task DeleteThroughFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, string requestId) =>
        throw new EncryptionKeyErasureNotSupported(identifier);

    /// <summary>
    /// Verify the bounded sweep and mark its request confirmed, after the caller's release grace (C4, C8).
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="requestId">The recorded request identity.</param>
    /// <returns>Async task.</returns>
    /// <exception cref="EncryptionKeyErasureNotSupported">The store has not adopted request-bounded erasure.</exception>
    Task ConfirmErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, string requestId) =>
        throw new EncryptionKeyErasureNotSupported(identifier);

    /// <summary>
    /// Authorize only the observed fence state (C2).
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="observedVersion">The version read by the caller.</param>
    /// <param name="observedLifecycle">The lifecycle read with that version.</param>
    /// <returns>Async task.</returns>
    /// <remarks>
    /// A retry succeeds without writing only at observedVersion + 1, with NewKeyAllowed and observedLifecycle + 1.
    /// Any later fence write throws EncryptionKeyFenceChanged. The lifecycle is supplied with the version so that
    /// a confirmation write cannot be mistaken for an authorization. Legacy providers retain their N behavior.
    /// </remarks>
    Task AllowNewKeyFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, ulong observedVersion, uint observedLifecycle) =>
        AllowNewKeyFor(eventStore, eventStoreNamespace, identifier);

    /// <summary>
    /// Save an <see cref="EncryptionKey"/> for a specific <see cref="EncryptionKeyIdentifier"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to save for.</param>
    /// <param name="key">The <see cref="EncryptionKey"/>.</param>
    /// <param name="revision">Optional <see cref="EncryptionKeyRevision"/>. Defaults to creating a new revision when not specified.</param>
    /// <returns>Async task.</returns>
    /// <exception cref="EncryptionKeyErased">Thrown when the write would undo a completed erasure.</exception>
    /// <remarks>
    /// Protocol stores ensure an empty fence before the first write, stage with its Version and Lifecycle, validate
    /// with a linearizable read, and conditionally publish only their own row (C3). Every read, including GetOrAdd's
    /// existing-key branch, excludes unpublished rows. Atomic in-memory stores perform these steps under one lock.
    /// Validation failures undo only the writer's own stage. Fence activity is confined to key operations, not appends (C7).
    /// A save at or below the <see cref="EncryptionKeyErasure.ErasedThrough"/> floor recorded for the identifier is
    /// refused, and so is a save of key material that was destroyed by an erasure — at any revision. Those two
    /// refusals are what stop a composed store healing a survivor back into a store that was erased, and a
    /// cross-event-store copy putting the original key material back where it was shredded.
    /// </remarks>
    Task SaveFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key, EncryptionKeyRevision? revision = null);

    /// <summary>
    /// Atomically get the existing <see cref="EncryptionKey"/> for an <see cref="EncryptionKeyIdentifier"/>,
    /// or persist and return the provided key when none exists yet.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to provision for.</param>
    /// <param name="key">The <see cref="EncryptionKey"/> to persist when none exists yet.</param>
    /// <returns>The existing key, or the provided key when it was the one persisted.</returns>
    /// <exception cref="EncryptionKeyErased">Thrown when the identifier was erased and no new lifecycle has been authorized.</exception>
    /// <remarks>
    /// <para>
    /// This is the get-or-create primitive for subject key provisioning. Concurrent or repeated callers for the
    /// same identifier — across a batch append, sibling projections, multiple silos, or a stale read that does not
    /// yet see a just-written key — must converge on a <b>single</b> persisted key pair, so that a value encrypted
    /// under the returned key can always be decrypted later. Unlike <see cref="SaveFor"/>, this never mints an
    /// additional revision when a key already exists; it reuses the initial revision. The default implementation is
    /// best-effort for stores without a native atomic insert-if-absent; stores that support one override this to be
    /// fully race-safe.
    /// </para>
    /// <para>
    /// It is also where a completed erasure is enforced. An identifier with an <see cref="EncryptionKeyErasure"/>
    /// recorded against it does not get a fresh key here — provisioning throws instead of quietly restarting
    /// protection for a person who asked to be forgotten. Once a new lifecycle has been authorized through
    /// <see cref="AllowNewKeyFor(EventStoreName, EventStoreNamespaceName, EncryptionKeyIdentifier)"/>, provisioning mints above the fence rather than back at the initial revision.
    /// </para>
    /// </remarks>
    async Task<EncryptionKey> GetOrAddFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key)
    {
        if (await TryGetFor(eventStore, eventStoreNamespace, identifier) is { } existing)
        {
            return existing;
        }

        var revision = (await GetErasureFor(eventStore, eventStoreNamespace, identifier)).RevisionForNewKey(identifier, key);
        await SaveFor(eventStore, eventStoreNamespace, identifier, key, revision);
        return await TryGetFor(eventStore, eventStoreNamespace, identifier) ?? key;
    }

    /// <summary>
    /// Read the latest key and its revision together, without provisioning a key.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <returns>The latest stored pair, or null if absent.</returns>
    Task<EncryptionKeyAtRevision?> TryGetLatestFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier);

    /// <summary>
    /// Read a published revision together with its staged lifecycle.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="revision">The stored revision.</param>
    /// <returns>The stored pair, or null if absent.</returns>
    /// <remarks>Legacy stores have no staged lifecycle; protocol stores must override this read.</remarks>
    async Task<EncryptionKeyAtRevision?> TryGetAtRevisionFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision revision) =>
        await TryGetFor(eventStore, eventStoreNamespace, identifier, revision) is { } key ? new(key, revision) : null;

    /// <summary>
    /// Get the existing key and revision, or persist a key above any authorized erasure floor.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <param name="key">The candidate key to persist on absence.</param>
    /// <returns>The existing or newly persisted key and revision.</returns>
    /// <remarks>Like GetOrAddFor, the default is best-effort; atomic stores override it.</remarks>
    async Task<EncryptionKeyAtRevision> GetOrAddWithRevisionFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key)
    {
        if (await TryGetLatestFor(eventStore, eventStoreNamespace, identifier) is { } existing)
        {
            return existing;
        }

        var revision = (await GetErasureFor(eventStore, eventStoreNamespace, identifier)).RevisionForNewKey(identifier, key);
        await SaveFor(eventStore, eventStoreNamespace, identifier, key, revision);
        return await TryGetLatestFor(eventStore, eventStoreNamespace, identifier) ?? new(key, revision);
    }

    /// <summary>
    /// Check if there is an <see cref="EncryptionKey"/> for a specific <see cref="EncryptionKeyIdentifier"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to check for.</param>
    /// <param name="revision">Optional <see cref="EncryptionKeyRevision"/>. Defaults to checking for the latest revision when not specified.</param>
    /// <returns>True if there is, false if not.</returns>
    Task<bool> HasFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null);

    /// <summary>
    /// Try to get an <see cref="EncryptionKey"/> for a specific <see cref="EncryptionKeyIdentifier"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to get for.</param>
    /// <param name="revision">Optional <see cref="EncryptionKeyRevision"/>. Defaults to retrieving the latest revision when not specified.</param>
    /// <returns>The <see cref="EncryptionKey"/>, or <see langword="null"/> when none exists (e.g. it was deleted for right-to-erasure).</returns>
    Task<EncryptionKey?> TryGetFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null);

    /// <summary>
    /// Get an <see cref="EncryptionKey"/> for a specific <see cref="EncryptionKeyIdentifier"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to get for.</param>
    /// <param name="revision">Optional <see cref="EncryptionKeyRevision"/>. Defaults to retrieving the latest revision when not specified.</param>
    /// <returns>The <see cref="EncryptionKey"/>.</returns>
    /// <exception cref="MissingEncryptionKey">Thrown when no key exists for the identifier.</exception>
    Task<EncryptionKey> GetFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null);

    /// <summary>
    /// Delete an <see cref="EncryptionKey"/> for a specific <see cref="EncryptionKeyIdentifier"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to delete for.</param>
    /// <param name="revision">Optional <see cref="EncryptionKeyRevision"/>. Defaults to deleting all revisions when not specified.</param>
    /// <returns>Async task.</returns>
    /// <remarks>
    /// Removing key material is not by itself an erasure — it leaves the same absence as "never provisioned", which
    /// is what lets a later provisioning or a cross-event-store copy put a key back. An erasure is
    /// <see cref="RecordErasureFor(EventStoreName, EventStoreNamespaceName, EncryptionKeyIdentifier)"/> followed by this; that order matters, because the fence has to be in place
    /// before the material is gone.
    /// </remarks>
    Task DeleteFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null);

    /// <summary>
    /// Get the <see cref="EncryptionKeyErasure"/> recorded for a specific <see cref="EncryptionKeyIdentifier"/>.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to get the erasure for.</param>
    /// <returns>The <see cref="EncryptionKeyErasure"/>, or <see langword="null"/> when the identifier was never erased here.</returns>
    /// <remarks>
    /// This is the distinction a key store cannot otherwise make: <see langword="null"/> means never erased —
    /// whether or not a key exists — and a record means erased, whether or not anything was there to erase. The
    /// default implementation answers <see langword="null"/> because a store that cannot record an erasure has
    /// never recorded one; <see cref="RecordErasureFor(EventStoreName, EventStoreNamespaceName, EncryptionKeyIdentifier)"/> refuses loudly rather than letting it pretend otherwise.
    /// </remarks>
    Task<EncryptionKeyErasure?> GetErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        Task.FromResult<EncryptionKeyErasure?>(null);

    /// <summary>
    /// Read the erasure fence freshly for release or provisioning, never from a cache.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <returns>The current fence, or null when no erasure has been recorded.</returns>
    Task<EncryptionKeyErasure?> GetErasureForRelease(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        GetErasureFor(eventStore, eventStoreNamespace, identifier);

    /// <summary>
    /// Record that an <see cref="EncryptionKeyIdentifier"/> has been erased, fencing off every revision and every
    /// piece of key material that exists for it right now.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to record the erasure for.</param>
    /// <returns>Async task.</returns>
    /// <exception cref="EncryptionKeyErasureNotSupported">Thrown when the store cannot record an erasure.</exception>
    /// <remarks>
    /// Call this <b>before</b> deleting the key material, not after: a fence written afterwards leaves a window in
    /// which the key is gone and nothing refuses a replacement, which is the exact window an erasure exists to
    /// close. Recording is idempotent and monotonic — the revision floor only rises and the fenced key material
    /// only accumulates, so recording twice, or recording over a fence a later lifecycle had opened, never weakens
    /// what is already fenced.
    /// </remarks>
    Task RecordErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        throw new EncryptionKeyErasureNotSupported(identifier);

    /// <summary>
    /// Authorize a later lawful lifecycle for an erased <see cref="EncryptionKeyIdentifier"/>, so that the next
    /// provisioning may mint a fresh key above the fence.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the key belongs to.</param>
    /// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the key belongs to.</param>
    /// <param name="identifier"><see cref="EncryptionKeyIdentifier"/> to authorize a new key for.</param>
    /// <returns>Async task.</returns>
    /// <exception cref="EncryptionKeyErasureNotSupported">Thrown when the store cannot record an erasure.</exception>
    /// <remarks>
    /// Erasure removes the key incarnation that exists now; it is not a permanent ban on the subject identifier.
    /// This is the deliberate, authorized step that lets the same person be protected again — it creates no key
    /// itself, and it never lifts the refusal of the destroyed key material, so the next key is a successor to the
    /// erased one and can decrypt nothing written before it. Calling it for an identifier that was never erased
    /// does nothing, because nothing is refusing.
    /// </remarks>
    Task AllowNewKeyFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        throw new EncryptionKeyErasureNotSupported(identifier);

    /// <summary>
    /// Atomically get the kernel-internal secret of an event store for a <see cref="InternalSecretPurpose"/>, or persist
    /// and return the provided candidate when none exists yet.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the secret belongs to.</param>
    /// <param name="purpose">The <see cref="InternalSecretPurpose"/> of the secret.</param>
    /// <param name="candidate">The secret to persist when none exists yet.</param>
    /// <returns>The stored secret, or the candidate when it was the one persisted.</returns>
    /// <exception cref="InternalSecretsNotSupported">Thrown when the store cannot hold internal secrets apart from subject keys.</exception>
    /// <remarks>
    /// <para>
    /// Internal secrets are stored in a location that is disjoint from every subject key location, so no
    /// <see cref="EncryptionKeyIdentifier"/>, event store or namespace passed to the subject key members can read,
    /// overwrite, erase or re-provision one. Concurrent callers converge on one stored secret.
    /// </para>
    /// <para>
    /// The default refuses: a store that has not implemented a disjoint location must not hold internal secrets.
    /// </para>
    /// </remarks>
    Task<EncryptionKey> GetOrAddInternalSecretFor(EventStoreName eventStore, InternalSecretPurpose purpose, EncryptionKey candidate) =>
        throw new InternalSecretsNotSupported(purpose);
}
