```csharp
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

public class StoredShipment
{
    public Guid Id { get; set; }
    public IEnumerable<StoredParcel> Parcels { get; set; } = [];
}

public class StoredParcel
{
    [BsonId]
    public Guid? CurrentId { get; set; }

    [BsonElement("Id")]
    public Guid? EarlierId { get; set; }

    [BsonIgnore]
    public Guid? Id => CurrentId ?? EarlierId;

    public string Destination { get; set; } = string.Empty;
}

public class StoredShipments(IMongoCollection<StoredShipment> collection)
{
    public IEnumerable<StoredShipment> WithParcel(Guid parcelId) =>
        collection
            .Find(Builders<StoredShipment>.Filter.ElemMatch(
                shipment => shipment.Parcels,
                parcel => parcel.CurrentId == parcelId || parcel.EarlierId == parcelId))
            .ToList();
}
```
