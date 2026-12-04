using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Defra.TradeImportsDataApi.Data.Entities;
using MongoDB.Driver;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace Defra.TradeImportsDataApi.Data.Mongo.Migrations;

public class AddTagsIndexToResourceEvents()
    : BtmsMigration("Add Tags index to ResourceEvent collection", new Version(1, 0, 14))
{
    public override async Task UpAsync(MigrationContext context)
    {
        var collection = context.Database.GetCollection<ResourceEventEntity>(
            typeof(ResourceEventEntity).DataEntityName()
        );

        await CreateIndex(
            collection,
            "TagsIdx",
            Builders<ResourceEventEntity>.IndexKeys.Ascending(x => x.Tags),
            cancellationToken: context.CancellationToken
        );
    }

    public override Task DownAsync(MigrationContext context)
    {
        var collection = context.Database.GetCollection<ResourceEventEntity>(
            typeof(ResourceEventEntity).DataEntityName()
        );
        return collection.Indexes.DropOneAsync("TagsIdx", context.CancellationToken);
    }
}
