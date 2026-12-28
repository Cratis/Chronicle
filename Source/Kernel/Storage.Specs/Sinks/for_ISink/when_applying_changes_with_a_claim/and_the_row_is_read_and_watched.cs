// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// The claim and its release must be invisible to readers and watchers.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class and_the_row_is_read_and_watched<THarness> : given.a_claimed_counter<THarness>
    where THarness : ISinkHarness, new()
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _quietPeriod = TimeSpan.FromSeconds(1);

    readonly System.Threading.Channels.Channel<ExpandoObject[]> _pages = System.Threading.Channels.Channel.CreateUnbounded<ExpandoObject[]>();
    IDictionary<string, object?> _row;
    ExpandoObject[] _written;
    ExpandoObject[] _next;
    bool _claimedBeforeRelease;
    bool _claimedAfterRelease;
    bool _releasedAnEmission;

    async Task Because()
    {
        // A sink may read the total and the page separately, so a row inserted in between can be emitted twice.
        // Store the row before watching to keep the total unchanged.
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(7), 9, SinkWriteMode.Always);
        using var subscription = _sink.ObserveInstances().Subscribe(page => _pages.Writer.TryWrite(page.ToArray()), error => _pages.Writer.TryComplete(error));
        await NextPage();
        await Deliver(Claim(), 1);
        _written = await NextPage();
        _row = (await _sink.FindOrDefault(_key))!;
        _claimedBeforeRelease = await _sink.HasClaim(_key, Claim());
        await _sink.ReleaseClaims([_key], [Claim()]);
        _claimedAfterRelease = await _sink.HasClaim(_key, Claim());
        _releasedAnEmission = await WaitForReleaseEmission();
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(2), 11, SinkWriteMode.Always);
        _next = await NextPage();
    }

    /// <summary>Verifies that the sink can not return claims.</summary>
    [Fact]
    public void should_not_return_claims() => _row.ContainsKey("__claims").ShouldBeFalse();

    /// <summary>Verifies that the sink can not emit claims.</summary>
    [Fact]
    public void should_not_emit_claims() => ((IDictionary<string, object?>)_written.Single()).ContainsKey("__claims").ShouldBeFalse();

    /// <summary>Verifies that the sink can emit the next change instead of the release.</summary>
    [Fact]
    public void should_emit_the_next_change_instead_of_the_release() => Convert.ToInt32(((IDictionary<string, object?>)_next.Single())["count"], System.Globalization.CultureInfo.InvariantCulture).ShouldEqual(2);

    /// <summary>Verifies that there was a claim to release.</summary>
    [Fact]
    public void should_release_a_stored_claim() => (_claimedBeforeRelease && !_claimedAfterRelease).ShouldBeTrue();

    /// <summary>Does not emit a change when only the claim is released.</summary>
    [Fact]
    public void should_stay_quiet_after_releasing_a_claim() => _releasedAnEmission.ShouldBeFalse();

    async Task<bool> WaitForReleaseEmission()
    {
        // Allow several SQL harness polls without changing the row; cancellation leaves the next page unconsumed.
        using var quiet = new CancellationTokenSource(_quietPeriod);
        try
        {
            return await _pages.Reader.WaitToReadAsync(quiet.Token);
        }
        catch (OperationCanceledException) when (quiet.IsCancellationRequested)
        {
            return false;
        }
    }

    Task<ExpandoObject[]> NextPage() => _pages.Reader.ReadAsync().AsTask().WaitAsync(_deadline);
}
