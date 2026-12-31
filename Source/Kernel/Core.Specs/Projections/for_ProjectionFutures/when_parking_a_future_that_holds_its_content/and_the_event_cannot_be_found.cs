// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_parking_a_future_that_holds_its_content;

[PerFactSpecificationLifecycle]
public class and_the_event_cannot_be_found : given.a_pending_future_with_content
{
    public enum Mismatch
    {
        Missing = 0,
        OtherEventType = 1,
        OtherEventSource = 2,
        RedactionOfAnotherEventSource = 3,
        RedactionOfAnotherEventType = 4
    }

    [Theory]
    [InlineData(Mismatch.Missing)]
    [InlineData(Mismatch.OtherEventType)]
    [InlineData(Mismatch.OtherEventSource)]
    [InlineData(Mismatch.RedactionOfAnotherEventSource)]
    [InlineData(Mismatch.RedactionOfAnotherEventType)]
    public async Task should_park_it_with_its_content(Mismatch mismatch)
    {
        ArrangeMismatch(mismatch);

        await ParkFuture();

        _isParked.ShouldBeTrue();
        await ShouldHoldContent(ParkReason.ReferenceNotEstablished);
    }

    [Theory]
    [InlineData(Mismatch.Missing, false)]
    [InlineData(Mismatch.RedactionOfAnotherEventSource, false)]
    [InlineData(Mismatch.RedactionOfAnotherEventType, false)]
    [InlineData(Mismatch.Missing, true)]
    public async Task should_strip_it_when_the_subject_is_erased_even_if_a_new_key_is_allowed(Mismatch mismatch, bool newKeyAllowed)
    {
        ArrangeMismatch(mismatch);
        Erase(Person, newKeyAllowed);

        await ParkFuture();

        _isParked.ShouldBeTrue();
        await ShouldBeStripped();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_use_the_event_source_when_no_subject_is_stored(bool isErased)
    {
        if (isErased)
        {
            Erase(Source);
        }

        await ParkFuture(WithContext(_future, context => context with { Subject = null! }));

        if (isErased)
        {
            await ShouldBeStripped();
        }
        else
        {
            await ShouldHoldContent(ParkReason.SubjectUnknown);
        }
    }

    [Fact]
    public async Task should_keep_the_content_when_nothing_identifies_the_subject()
    {
        await ParkFuture(WithContext(_future, context => context with { Subject = null!, EventSourceId = EventContext.Empty.EventSourceId }));

        await ShouldHoldContent(ParkReason.SubjectUnknown);
    }

    void ArrangeMismatch(Mismatch mismatch)
    {
        switch (mismatch)
        {
            case Mismatch.OtherEventType:
                Append(WithContext(_future, context => context with { EventType = new("another", 1) }));
                break;

            case Mismatch.OtherEventSource:
                Append(WithContext(_future, context => context with { EventSourceId = "another-source" }));
                break;

            case Mismatch.RedactionOfAnotherEventSource:
                Redact(_future, "another-source");
                break;

            case Mismatch.RedactionOfAnotherEventType:
                Redact(_future, originalEventType: "another");
                break;
        }
    }

    async Task ShouldHoldContent(ParkReason reason)
    {
        var parked = (await Parked()).Single();
        parked.Reason.ShouldEqual(reason);
        parked.Future.IsReference.ShouldBeFalse();
        parked.Future.Event.Content.ShouldEqual(_future.Event.Content);
        (await Pending()).Length.ShouldEqual(0);
    }

    async Task ShouldBeStripped()
    {
        var parked = (await Parked()).Single();
        parked.Reason.ShouldEqual(ParkReason.SubjectErased);
        parked.Future.Event.Content.ShouldBeEmpty();
        parked.Future.CanonicalParentKey.ShouldBeNull();
        (await Pending()).Length.ShouldEqual(0);
    }
}
