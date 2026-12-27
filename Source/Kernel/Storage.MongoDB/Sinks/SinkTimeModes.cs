// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Picks the <see cref="SinkTimeMode"/> that fits the container a sink currently routes to.
/// </summary>
/// <param name="requested">The mode of the format requested for the containers the sink creates.</param>
/// <param name="createOther">Creates the mode of the other format, the first time a container needs it.</param>
/// <param name="collections">The <see cref="SinkCollections"/> knowing the format of the containers.</param>
internal sealed class SinkTimeModes(SinkTimeMode requested, Func<SinkTimeMode> createOther, SinkCollections collections)
{
    readonly Lazy<SinkTimeMode> _other = new(createOther);

    /// <summary>
    /// Gets the mode of the requested format.
    /// </summary>
    internal SinkTimeMode Requested { get; } = requested;

    /// <summary>
    /// Gets the mode of the known format, without asking the server. It is the requested one when the format is not known,
    /// or when the known format cannot be used, which <see cref="Capture"/> reports.
    /// </summary>
    internal SinkTimeMode Current
    {
        get
        {
            try
            {
                return collections.KnownFormat is { } known ? ModeFor(known) : Requested;
            }
            catch (TimesOfDayAsTextNotSupportedWithProjectionGenerations)
            {
                return Requested;
            }
        }
    }

    /// <summary>
    /// Gets the mode to use for one operation, asking the server only when the format is not known.
    /// </summary>
    /// <returns>The mode; <see cref="Current"/> when replay is refused, as nothing can be written then.</returns>
    internal ValueTask<SinkTimeMode> Capture()
    {
        if (collections.ReplayWasRefused) return new(Current);

        return collections.KnownFormat is { } known ? new(ModeFor(known)) : Resolve();
    }

    /// <summary>
    /// Forgets the known formats, so the next capture asks the server.
    /// </summary>
    internal void Forget() => collections.ForgetFormat();

    async ValueTask<SinkTimeMode> Resolve() => ModeFor(await collections.ResolveFormat());

    SinkTimeMode ModeFor(TimeOfDayFormat format) => format == Requested.Format ? Requested : _other.Value;
}
