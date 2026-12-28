```csharp
public static class OrderHistory
{
    public static async Task InspectOrderHistory(IEventStore eventStore, ReadModelKey orderId)
    {
        var range = new ReadModelSnapshotRange(From: new EventSequenceNumber(12), Limit: 20);
        ReadModelSnapshotPage<Order> page;
        do
        {
            page = await eventStore.ReadModels.GetSnapshotsById<Order>(orderId, range);
            foreach (var snapshot in page.Snapshots)
            {
                Console.WriteLine($"{snapshot.Occurred}: {snapshot.Events.Count()} events");
            }

            range = range with { ContinuationToken = page.ContinuationToken };
        }
        while (page.HasMore);
    }
}
```
