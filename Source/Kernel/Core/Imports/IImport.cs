// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage.Imports;
using Orleans.CodeGeneration;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Defines an import session, keyed by <see cref="ImportKey"/>. It owns the import's state; staging and the commit
/// do their work elsewhere and report here.
/// </summary>
[Version(4)]
public interface IImport : IGrainWithStringKey
{
    /// <summary>
    /// Begins the import, or returns it when it was already begun for the same event sequence.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> the import targets.</param>
    /// <param name="onInvalid">What the import does with invalid events.</param>
    /// <returns>The <see cref="ImportOperationResult"/>.</returns>
    Task<ImportOperationResult> Begin(EventSequenceId eventSequenceId, OnInvalidEvent onInvalid);

    /// <summary>
    /// Gets the import.
    /// </summary>
    /// <returns>The <see cref="ImportRecord"/>, or null when it was never begun.</returns>
    Task<ImportRecord?> Get();

    /// <summary>
    /// Checks that the import accepts chunks, abandoning it first when it has outlived its staging retention.
    /// </summary>
    /// <returns>The <see cref="ImportOperationResult"/>.</returns>
    Task<ImportOperationResult> EnsureAcceptsChunks();

    /// <summary>
    /// Records that a chunk was staged, or removes it from staging if the import refuses it. An open import refuses a
    /// chunk whose events were checked for another event sequence than the one it targets.
    /// </summary>
    /// <param name="summary">The <see cref="ImportChunkSummary"/>.</param>
    /// <returns>True when the chunk belongs to the import; false when the chunk was refused and removed.</returns>
    Task<bool> ChunkStaged(ImportChunkSummary summary);

    /// <summary>
    /// Removes a staged chunk whose events were checked for another event sequence than the one the import targets, so
    /// the chunk can be staged again. It does nothing to any other chunk, or once the import accepts no more chunks.
    /// </summary>
    /// <remarks>
    /// An import that is begun again with the same identifier can target another event sequence than the import a chunk
    /// was checked for. The import compares the stored chunk with its own record and removes it in the same call, so a
    /// chunk that was staged again in the meantime is kept.
    /// </remarks>
    /// <param name="chunkIndex">The index of the chunk.</param>
    /// <returns>Awaitable task.</returns>
    Task RemoveChunkCheckedForAnotherSequence(int chunkIndex);

    /// <summary>
    /// Closes staging, checks the counts the client declares and starts the commit.
    /// </summary>
    /// <param name="expectedChunks">How many chunks the client added.</param>
    /// <param name="expectedEvents">How many events the client added.</param>
    /// <returns>The <see cref="ImportOperationResult"/>.</returns>
    Task<ImportOperationResult> Complete(int expectedChunks, long expectedEvents);

    /// <summary>
    /// Closes staging and starts the commit on behalf of the authenticated caller.
    /// </summary>
    /// <param name="expectedChunks">How many chunks the client added.</param>
    /// <param name="expectedEvents">How many events the client added.</param>
    /// <param name="caller">The issuer-qualified caller, captured by the kernel.</param>
    /// <returns>The outcome of closing the import.</returns>
    Task<ImportOperationResult> Complete(int expectedChunks, long expectedEvents, PrincipalKey? caller);

    /// <summary>
    /// Closes staging and starts the commit using the kernel's admission decision.
    /// </summary>
    /// <param name="expectedChunks">How many chunks the client added.</param>
    /// <param name="expectedEvents">How many events the client added.</param>
    /// <param name="caller">The issuer-qualified caller, captured by the kernel.</param>
    /// <param name="admission">The basis for the admission, if recorded.</param>
    /// <returns>The outcome of closing the import.</returns>
    Task<ImportOperationResult> Complete(int expectedChunks, long expectedEvents, PrincipalKey? caller, ImportAdmission? admission);

    /// <summary>
    /// Abandons the import and discards its staging, when it is still staging.
    /// </summary>
    /// <param name="reason">Why the import is abandoned.</param>
    /// <returns>The <see cref="ImportOperationResult"/>.</returns>
    Task<ImportOperationResult> Abandon(string reason);

    /// <summary>
    /// Abandons the import when it has been open longer than the staging retention without activity.
    /// </summary>
    /// <returns>True when it was abandoned.</returns>
    Task<bool> AbandonIfExpired();

    /// <summary>
    /// Fails the import before anything was committed, because validation rejected events.
    /// </summary>
    /// <param name="rejections">The rejected events.</param>
    /// <returns>Awaitable task.</returns>
    Task ValidationRejected(IEnumerable<ImportRejection> rejections);

    /// <summary>
    /// Moves the import into committing.
    /// </summary>
    /// <param name="committedFrom">The sequence number from which the commit appends; nothing of the import is below it.</param>
    /// <returns>Awaitable task.</returns>
    Task CommitStarted(EventSequenceNumber committedFrom);

    /// <summary>
    /// Records the settlement of one committed chunk; this is the commit's checkpoint.
    /// </summary>
    /// <remarks>
    /// A chunk that settles after the import was failed mid-commit is recorded too, since its events are in the log; the
    /// import stays failed.
    /// </remarks>
    /// <param name="chunkIndex">The staged chunk that settled.</param>
    /// <param name="outcomes">How each of its events settled.</param>
    /// <returns>Awaitable task.</returns>
    Task ChunkCommitted(int chunkIndex, IEnumerable<ImportEventOutcome> outcomes);

    /// <summary>
    /// Completes the import once every chunk settled.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task CommitCompleted();

    /// <summary>
    /// Fails the import and discards its staging. Events it committed stay committed.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>Awaitable task.</returns>
    Task Fail(string reason);

    /// <summary>
    /// Fails the import when it has been validating or committing for longer than the staging retention without
    /// progress and no commit job is left to finish it.
    /// </summary>
    /// <remarks>
    /// A commit job that is still there, running or stopped, resumes from the checkpoint, as after a kernel outage longer
    /// than the retention, so the import is left to it. When the jobs cannot be read, the import is left until the next check.
    /// </remarks>
    /// <returns>True when it was failed.</returns>
    Task<bool> FailIfStalled();

    /// <summary>
    /// Removes the import and anything left of its staging, when it ended longer ago than the staging retention without
    /// starting its commit.
    /// </summary>
    /// <remarks>
    /// An import that completed, or that failed once its commit had started, is kept: beginning it again returns it, so the
    /// events it committed are not appended again.
    /// </remarks>
    /// <returns>True when it was removed.</returns>
    Task<bool> RemoveIfExpired();

    /// <summary>
    /// Discards what an ended import no longer needs: the import itself when <see cref="RemoveIfExpired"/> would remove it,
    /// otherwise the chunks left in its staging. It does nothing to an import that has not ended.
    /// </summary>
    /// <remarks>
    /// The import decides from its own record and acts in the same call, so staging belonging to an import begun again with
    /// the same identifier is never removed.
    /// </remarks>
    /// <returns>True when the import was removed.</returns>
    Task<bool> DiscardIfEnded();
}
