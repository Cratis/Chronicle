// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels;

/// <content>
/// Tells every server in the cluster that a read model's definition changed, before the replays into its new sink start.
/// </content>
public partial class ReadModelsManager
{
    /// <summary>
    /// A change that not every server has answered is announced again every five seconds. The timer keeps the manager active:
    /// a manager collected while idle would forget the change, and the replays waiting for it would never start.
    /// </summary>
    internal static readonly GrainTimerCreationOptions AnnouncementTimerOptions = new()
    {
        DueTime = TimeSpan.FromSeconds(5),
        Period = TimeSpan.FromSeconds(5),
        Interleave = false,
        KeepAlive = true
    };

    readonly Dictionary<ReadModelIdentifier, PendingAnnouncement> _pendingAnnouncements = [];
    RunningAnnouncement? _runningAnnouncement;
    IGrainTimer? _announcementTimer;

    /// <summary>
    /// Gets or sets how long the registration that changed a definition waits for the servers. After that it succeeds anyway, and
    /// the timer carries on: a server that does not answer must not keep clients from registering.
    /// </summary>
    internal TimeSpan AnnouncementWait { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Notes that a stored definition changed and has to be announced, once it has been applied on this server.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelIdentifier"/> of the changed read model.</param>
    /// <param name="replay">The replays to start when every server knows the definition, if the read model moved to another sink.</param>
    void NoteChange(ReadModelIdentifier readModel, SinkChangeReplay? replay)
    {
        // Only the newest definition is announced. Replays that still wait for the one it replaces wait for this one instead.
        _pendingAnnouncements.TryGetValue(readModel, out var replaced);
        _pendingAnnouncements[readModel] = new(replay ?? replaced?.Replay);
    }

    /// <summary>
    /// Announces the noted changes among some definitions that have now been applied on this server.
    /// </summary>
    /// <param name="definitions">The applied <see cref="ReadModelDefinition">definitions</see>.</param>
    /// <returns>Awaitable task.</returns>
    async Task AnnounceApplied(IEnumerable<ReadModelDefinition> definitions)
    {
        var applied = false;
        foreach (var definition in definitions)
        {
            if (_pendingAnnouncements.TryGetValue(definition.Identifier, out var pending) && !pending.IsApplied)
            {
                pending.IsApplied = true;
                applied = true;
            }
        }

        // Only the registration bringing a change waits. This grain handles one registration at a time, so if every client
        // registering meanwhile waited as well, they would queue up behind a server that does not answer.
        await AnnouncePending(applied ? AnnouncementWait : TimeSpan.Zero);
    }

    /// <summary>
    /// Announces the applied changes, one announcement at a time, and starts the replays of those every server has answered.
    /// </summary>
    /// <param name="wait">How long to wait for the servers. An announcement that takes longer keeps running and is picked up later.</param>
    /// <returns>Awaitable task.</returns>
    async Task AnnouncePending(TimeSpan wait)
    {
        Task? expiry = null;
        try
        {
            while (_runningAnnouncement is not null || _pendingAnnouncements.Values.Any(_ => _.IsApplied))
            {
                var announcement = _runningAnnouncement ??= BeginAnnouncement();
                if (!announcement.Unanswered.IsCompleted)
                {
                    expiry ??= Task.Delay(wait);
                    await Task.WhenAny(announcement.Unanswered, expiry);
                    if (!announcement.Unanswered.IsCompleted) return;
                }

                _runningAnnouncement = null;
                var everyoneAnswered = await Conclude(announcement);

                // A change noted while this announcement was running has not had its own yet.
                if (!everyoneAnswered && !_pendingAnnouncements.Any(_ => _.Value.IsApplied && !announcement.Covers(_.Key, _.Value))) return;
            }
        }
        finally
        {
            WatchPendingAnnouncements();
        }
    }

    RunningAnnouncement BeginAnnouncement()
    {
        var changes = _pendingAnnouncements.Where(_ => _.Value.IsApplied).ToDictionary();
        return new(changes, Announce([.. changes.Keys]));
    }

    async Task<IEnumerable<UnansweredAnnouncement>> Announce(ReadModelIdentifier[] readModels)
    {
        if (announcer is null) return [];

        try
        {
            return await announcer.Announce(this.GetPrimaryKeyString(), readModels);
        }
#pragma warning disable CA1031 // Not finding the servers is one more way of not getting an answer.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            return [new(string.Empty, exception)];
        }
    }

    async Task<bool> Conclude(RunningAnnouncement announcement)
    {
        var unanswered = (await announcement.Unanswered).ToArray();
        foreach (var (readModel, change) in announcement.Changes)
        {
            // A change that was replaced meanwhile has nothing left to do: the newer one is announced on its own.
            if (!_pendingAnnouncements.TryGetValue(readModel, out var pending) || !ReferenceEquals(pending, change)) continue;

            if (unanswered.Length > 0)
            {
                Warn(readModel, change, unanswered);
                continue;
            }

            if (change.Replay is not null)
            {
                await sinkChangeReplays!.Start(change.Replay);
            }

            _pendingAnnouncements.Remove(readModel);
        }

        return unanswered.Length == 0;
    }

    void Warn(ReadModelIdentifier readModel, PendingAnnouncement change, IEnumerable<UnansweredAnnouncement> unanswered)
    {
        var eventStore = (EventStoreName)this.GetPrimaryKeyString();
        foreach (var (server, reason) in unanswered)
        {
            if (!change.WarnedAbout.Add(server)) continue;

            if (server.Length == 0)
            {
                _logger.ChangedReadModelNotAnnounced(eventStore, readModel, reason);
            }
            else
            {
                _logger.ServerDidNotAnswerChangedReadModel(server, eventStore, readModel, reason);
            }
        }
    }

    void WatchPendingAnnouncements()
    {
        if (_pendingAnnouncements.Count == 0)
        {
            _announcementTimer?.Dispose();
            _announcementTimer = null;
            return;
        }

        _announcementTimer ??= this.RegisterGrainTimer(_ => AnnouncePending(TimeSpan.Zero), AnnouncementTimerOptions);
    }

    /// <summary>
    /// A changed definition not every server is known to have heard of. A newer change is a new instance, never an update of this one.
    /// </summary>
    /// <param name="replay">The replays to start when every server has answered, if any.</param>
    sealed class PendingAnnouncement(SinkChangeReplay? replay)
    {
        public SinkChangeReplay? Replay { get; } = replay;

        public bool IsApplied { get; set; }

        public HashSet<string> WarnedAbout { get; } = [];
    }

    sealed record RunningAnnouncement(IReadOnlyDictionary<ReadModelIdentifier, PendingAnnouncement> Changes, Task<IEnumerable<UnansweredAnnouncement>> Unanswered)
    {
        public bool Covers(ReadModelIdentifier readModel, PendingAnnouncement change) =>
            Changes.TryGetValue(readModel, out var covered) && ReferenceEquals(covered, change);
    }
}
