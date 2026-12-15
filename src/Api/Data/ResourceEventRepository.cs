using System.Text.Json;
using Defra.TradeImportsDataApi.Api.Configuration;
using Defra.TradeImportsDataApi.Api.Utils;
using Defra.TradeImportsDataApi.Data;
using Defra.TradeImportsDataApi.Data.Entities;
using Defra.TradeImportsDataApi.Data.Extensions;
using Defra.TradeImportsDataApi.Domain.Events;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

namespace Defra.TradeImportsDataApi.Api.Data;

public class ResourceEventRepository(IDbContext dbContext, IOptions<ResourceEventOptions> options)
    : IResourceEventRepository
{
    public ResourceEventEntity Insert<T>(ResourceEvent<T> @event)
    {
        var entity = new ResourceEventEntity
        {
            Id = ObjectId.GenerateNewId().ToString(),
            ResourceId = @event.ResourceId,
            ResourceType = @event.ResourceType,
            SubResourceType = @event.SubResourceType,
            Operation = @event.Operation,
            Message = JsonSerializer.Serialize(@event, JsonSettings.Instance),
            ExpiresAt = DateTime.UtcNow.Add(TimeSpan.FromDays(options.Value.TtlDays)), // See index for where TTL if enforced
        };

        dbContext.ResourceEvents.Insert(entity);

        return entity;
    }

    public ResourceEventEntity UpdateProcessed(ResourceEventEntity entity)
    {
        dbContext.ResourceEvents.Update(
            entity,
            x =>
            {
                // Update in memory item now and set field to match value,
                // but will only be saved if Save is called
                entity.Published = DateTime.UtcNow;
                x.Set(y => y.Published, entity.Published);
            },
            entity.ETag
        );

        return entity;
    }

    /// <summary>
    /// Returns all events for the resource ID, plus events for any composite
    /// {chedId}_{mrn} resource IDs (CHED reservations) that relate to it.
    ///
    /// Avoids a collection scan:
    /// - CHED: an anchored prefix match "^{chedId}_" is served by the ResourceId index
    ///   as a range scan, and also picks up events for reservations since deleted.
    /// - MRN: an "ends with" match cannot use an index, so the composite IDs are resolved
    ///   from the ChedReservation collection via its Reservation.Mrn index.
    /// </summary>
    public async Task<List<ResourceEventEntity>> GetAll(string resourceId, CancellationToken cancellationToken)
    {
        var reservationIds = await dbContext
            .ChedReservations.Where(x => x.Reservation.Mrn == resourceId)
            .Select(x => x.Id)
            .ToListWithFallbackAsync(cancellationToken);
        var resourceIds = reservationIds.Append(resourceId).Distinct().ToArray();
        var tag = resourceId.ToLowerInvariant();
        var compositePrefix = $"{resourceId}_";

        return await dbContext
            .ResourceEvents.Where(x =>
                resourceIds.Contains(x.ResourceId) || x.ResourceId.StartsWith(compositePrefix) || x.Tags.Contains(tag)
            )
            .ToListWithFallbackAsync(cancellationToken);
    }
}
