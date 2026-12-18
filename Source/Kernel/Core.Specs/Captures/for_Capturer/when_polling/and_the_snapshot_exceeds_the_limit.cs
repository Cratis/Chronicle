// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_the_snapshot_exceeds_the_limit : given.a_capturer
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_log_the_failure_without_saving_or_appending(bool replayPending)
    {
        const string Key = "café";
        var item = Item("active");
        item["id"] = Key;
        var content = item.ToJsonString();
        _maximumSnapshotBytes = Encoding.UTF8.GetByteCount(content) + Key.Length;
        if (replayPending)
        {
            _observations[PendingId] = new CapturePendingCycle(Guid.NewGuid(), []).Create(Baseline, _capture.Declaration, [new CaptureObservedItem(Key, content)]);
        }
        else
        {
            _sourceItems.Add(item);
        }

        await Start();

        _cycleErrors.Single().ShouldBeOfExactType<CaptureSnapshotTooLarge>();
        _observationWrites.ShouldBeEmpty();
        _appends.ShouldBeEmpty();
    }
}
