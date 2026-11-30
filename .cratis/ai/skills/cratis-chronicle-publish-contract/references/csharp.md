<!-- cratis-ai-managed: skills/cratis-chronicle-publish-contract/references/csharp.md -->
# Publish an author's listing without sharing the internal review

With `Cratis.Chronicle` in both hosts, share only the contract type. `[EventStore("library")]` supplies the contract's origin and registers it as public; `[Public]` is unnecessary here.

```csharp
using Cratis.Chronicle.Events;

namespace Library.Contracts;

[EventType, EventStore("library")]
public record AuthorListed(string PublicName);
```

In the `library` producer, keep `AuthorReviewed` private. To publish listing changes, make the public event the projection target. The projection compares the mapped state for the author with the previous publication. A later review with the same approved name does not publish another event during normal processing. For one publication per review, use the [keyed outbox append](#choose-a-keyed-outbox-append-per-review) instead. Map only the public field. The event target publishes to the outbox without an explicit sink or destination. The sink forwards subject and other event metadata, so use opaque source and subject IDs and do not put personal data in metadata.

```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;
using Library.Contracts;

namespace Library.Features.Authors.Publication;

[EventType]
public record AuthorReviewed(string ApprovedName);

public class ListingPublisher : IProjectionFor<AuthorListed>
{
    public void Define(IProjectionBuilderFor<AuthorListed> builder) => builder
        .From<AuthorReviewed>(from => from.Set(listing => listing.PublicName).To(review => review.ApprovedName));
}
```

In the `directory` consumer, handle `AuthorListed` in a discovered observer with no explicit sequence override. Chronicle uses the shared origin to forward from the library outbox and selects `inbox-library` for the observer. Do not also register a named subscription for this default path. Keep the observer's inferred events from one source store. If a producer observer consumes the same contract locally, point it explicitly at the outbox; the same-store origin does not infer that sequence.

## Check the public handoff

Append a private `AuthorReviewed` for a test author with source ID `id` in disposable stores. In the directory service, use the scoped `IEventStore`:

```csharp
var inbox = consumer.GetEventSequence($"{EventSequenceId.InboxPrefix}library");
var events = await inbox.GetFromSequenceNumber(EventSequenceNumber.First, id);
```

Poll with a bounded wait for `AuthorListed` with the public name and verify `AuthorReviewed` is absent. If the listing is missing, check the producer outbox first, then the subscription and `inbox-library`. Check the consumer observer separately. Replay can publish a new event rather than replacing the old inbox row; use the business key for an upsert when the listing represents current state.

## Choose explicit subscription management

Choose this when registration or the forwarding filter must be managed independently of observer discovery. From the destination store, register the subscription and explicitly route its consuming observer to the resulting inbox:

```csharp
await consumer.Subscriptions.Subscribe("library-listings", "library",
    subscription => subscription.WithEventType<AuthorListed>());
```

Keep the event filter explicit so the subscription cannot broaden to all registered public types. If contracts cannot carry source metadata but an observer still owns the subscription, put `[EventStore("library")]` on that observer instead; do not combine that observer attribute with an explicit sequence.

## Choose a keyed outbox append per review

Choose this when each review must publish a fact, even if the public payload is unchanged. Do not also run the publishing projection for these reviews. Before the first attempt, retain the inputs, route, and a `publicationId` unique to the logical review, not the author or payload. The two writes are not atomic.

```csharp
// Features/Authors/Publication/ListingExchange.cs
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Library.Features.Authors;
using Library.Contracts;

namespace Library.Features.Authors.Publication;

public static class ListingExchange
{
    public static async Task<AppendResult> Publish(IEventStore producer, AuthorId id, string publicName, Guid publicationId)
    {
        var review = await producer.EventLog.AppendOnce(id, new AuthorReviewed(publicName), new IdempotencyKey($"review:{publicationId:N}"));
        if (!review.IsSuccess || review.HasIdempotencyConflicts) return review;
        var outbox = producer.GetEventSequence(EventSequenceId.Outbox);
        return await outbox.AppendOnce(id, new AuthorListed(publicName), new IdempotencyKey($"listing:{publicationId:N}"));
    }
}
```

`AuthorId` is the source key. Require `result.IsSuccess && !result.HasIdempotencyConflicts`. If the acknowledgement is lost, retry with exactly the same ID and inputs; a matching committed append is not repeated. Stop on a key conflict and reconcile rather than generating another key.

In disposable stores, submit two reviews for the same author and name with different publication IDs and retry the first with its original ID and inputs. Require all three calls to report success without conflicts. The first two should report `Appended` and the retry should report `AlreadyAppended`. With a bounded wait, verify two distinct `AuthorListed` positions with that name in the inbox and no `AuthorReviewed` there. Repeating a review is not the same as retrying an attempt.
