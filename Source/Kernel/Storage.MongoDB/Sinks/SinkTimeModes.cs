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
    /// Gets whether the format other than the requested one can be used. It can unless set.
    /// </summary>
    internal bool CanUseOther { get; init; } = true;

    /// <summary>
    /// Gets whether the sink currently routes to the read model itself.
    /// </summary>
    internal bool RoutesToPrimary => collections.RoutesToPrimary;

    /// <summary>
    /// Gets the mode of the known format, without asking the server. It is the requested one when the format is not known,
    /// or when the known format cannot be used, which <see cref="Capture"/> reports.
    /// </summary>
    internal SinkTimeMode Current =>
        collections.KnownFormat is { } known && (known == Requested.Format || CanUseOther) ? ModeFor(known) : Requested;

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
    /// Gets the mode for one operation on the read model itself while the sink routes elsewhere, such as to a replay shadow.
    /// </summary>
    /// <param name="createMissing">Whether to create a missing container when text is requested.</param>
    /// <returns>The mode of the format the read model holds, which the shadow may not share.</returns>
    internal async ValueTask<SinkTimeMode> CapturePrimary(bool createMissing) => ModeFor(await collections.ResolvePrimaryFormat(createMissing));

    /// <summary>
    /// Forgets the known formats, so the next capture asks the server.
    /// </summary>
    internal void Forget() => collections.ForgetFormat();

    /// <summary>
    /// Asks the server for the format of the container again, without making its mode.
    /// </summary>
    /// <returns>The format; null when replay is refused, as the server cannot be asked then.</returns>
    internal async ValueTask<TimeOfDayFormat?> FindFormatAgain()
    {
        if (collections.ReplayWasRefused) return null;

        Forget();
        return await collections.ResolveFormat();
    }

    /// <summary>
    /// Forgets that a container holds dates when text is requested, so the next capture asks the server.
    /// </summary>
    /// <remarks>
    /// The server refuses a text write in a container of dates, but a delete, join or child removal made for dates matches
    /// nothing in a container of text and looks like a success. The container only holds dates until its next replay ends.
    /// </remarks>
    internal void ForgetDatesWhenTextIsRequested() => collections.ForgetDatesWhenTextIsRequested();

    /// <summary>
    /// Finds the format of the container that writes made for dates are about to be sent to.
    /// </summary>
    /// <returns>The format; null when replay is refused, as nothing can be written then.</returns>
    internal async ValueTask<TimeOfDayFormat?> FindFormatForDates()
    {
        if (collections.ReplayWasRefused) return null;

        ForgetDatesWhenTextIsRequested();
        return await collections.ResolveFormat();
    }

    async ValueTask<SinkTimeMode> Resolve() => ModeFor(await collections.ResolveFormat());

    SinkTimeMode ModeFor(TimeOfDayFormat format) => format == Requested.Format ? Requested : _other.Value;
}
