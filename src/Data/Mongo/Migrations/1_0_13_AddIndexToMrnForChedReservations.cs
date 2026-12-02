using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Defra.TradeImportsDataApi.Data.Entities;
using MongoDB.Driver;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace Defra.TradeImportsDataApi.Data.Mongo.Migrations;

public class AddIndexToMrnForChedReservations()
    : BtmsMigration("Add Mrn index for reservations", new Version(1, 0, 13))
{
    public override async Task UpAsync(MigrationContext context)
    {
        var collection = context.Database.GetCollection<ChedReservationEntity>(
            typeof(ChedReservationEntity).DataEntityName()
        );

        await CreateIndex(
            collection,
            "MrnIdx",
            Builders<ChedReservationEntity>.IndexKeys.Ascending(x => x.Reservation.Mrn),
            cancellationToken: context.CancellationToken
        );
    }

    public override Task DownAsync(MigrationContext context)
    {
        var collection = context.Database.GetCollection<ChedReservationEntity>(
            typeof(ChedReservationEntity).DataEntityName()
        );
        return collection.Indexes.DropOneAsync("MrnIdx", context.CancellationToken);
    }
}
