<!-- cratis-ai-managed: skills/cratis-screenplay-model-translation/references/translation-scenarios.md -->
# Translation scenarios

## Contents

- Source-keyed foreign events
- Publication and outbox history
- An unchanged record with a still-true guard

## Source-keyed foreign events

Both foreign events carry the same typed key. `is event source` makes that key the foreign fixture source as well as the local append destination.

```play
concept TripId : Uuid
module Rentals
  feature Trips
    slice Translate ReceiveTrips
      direction inbound
      event TripBooked from "mobility"
        tripId TripId
        status String
      event TripCancelled from "mobility"
        tripId TripId
        status String
      event TripRecorded
        tripId TripId
      event TripStatusChanged
        status String
      capture TripFeed
        source events
          from TripBooked
          from TripCancelled
        key tripId is event source
        append TripRecorded
          when added
            tripId = $.tripId
        append TripStatusChanged
          when status
            status = $.status
      specification CancellingATrip
        given TripBooked
          tripId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          status = "booked"
        when append TripCancelled
          tripId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          status = "cancelled"
        then TripStatusChanged
          for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          status = "cancelled"
```

Check that cancellation appends just `TripStatusChanged` at the trip's key. If the transport supplies its own routing value, add a case proving that an explicit foreign `for` that disagrees with the key is rejected.

## Publication and outbox history

Declare both private inputs elsewhere in the model, with commands producing them for a UUID source or its identifier concept. Matching `minutes` properties map by name. The first scenario checks publication. The **outbox-history scenario is reference-only, not a generated Stage fixture**: it supplies both prior triggering and public events. If Stage renders the application, inspect Refusals and test actual outbox deduplication separately.

```play
module Rentals
  feature Returns
    slice Translate PublishRentalEnded
      direction outbound
      public event RentalEnded
        minutes Int
      projection RentalEndedPublisher => RentalEnded
        from RentalReturned
        from RentalCorrected
      specification PublishingAReturnedRental
        when append RentalReturned
          for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          minutes = 42
        then RentalEnded
          for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          minutes = 42
      specification UnchangedCorrectionIsNotRepublished
        given RentalReturned
          for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          minutes = 42
        given RentalEnded
          for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          minutes = 42
        when append RentalCorrected
          for "3fa85f64-5717-4562-b3fc-2c963f66afa6"
          minutes = 42
        then no events
```

## An unchanged record with a still-true guard

A Boolean guard tests current state, not a threshold crossing. This deliberately appends on redelivery; use a change guard or deduplicate in the adapter if an occurrence should be recorded only once.

```play
module Rentals
  feature Stations
    slice Translate ObserveCapacity
      direction inbound
      event StationCapacityObserved
        capacity Int
      capture CapacityReadings
        key stationId
        append StationCapacityObserved
          when `capacity > 0`
            capacity = $.capacity
      specification SamePositiveCapacityStillAppends
        given capture CapacityReadings
          stationId = "station-7"
          capacity  = 20
        when capture CapacityReadings
          stationId = "station-7"
          capacity  = 20
        then StationCapacityObserved
          for "station-7"
          capacity = 20
```
