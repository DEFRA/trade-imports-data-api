using Defra.TradeImportsDataApi.Api.Data;
using Defra.TradeImportsDataApi.Data;
using Defra.TradeImportsDataApi.Data.Entities;
using Defra.TradeImportsDataApi.Domain.Events;

namespace Defra.TradeImportsDataApi.Api.Services;

public class GmrService(
    IDbContext dbContext,
    IGmrRepository gmrRepository,
    IImportPreNotificationRepository importPreNotificationRepository,
    ICustomsDeclarationRepository customsDeclarationRepository,
    IResourceEventRepository resourceEventRepository
) : IGmrService
{
    public Task<GmrEntity?> GetGmr(string id, CancellationToken cancellationToken) =>
        gmrRepository.Get(id, cancellationToken);

    public async Task<List<GmrEntity>> GetGmrByChedId(string chedId, CancellationToken cancellationToken)
    {
        var customsDeclarationIdentifier = await importPreNotificationRepository.GetCustomsDeclarationIdentifier(
            chedId,
            cancellationToken
        );
        if (customsDeclarationIdentifier == null)
            return [];

        var customsDeclarationIds = await customsDeclarationRepository.GetAllIds(
            customsDeclarationIdentifier,
            cancellationToken
        );
        if (customsDeclarationIds.Count == 0)
            return [];

        return await gmrRepository.GetAll([.. customsDeclarationIds], cancellationToken);
    }

    public async Task<GmrEntity> Insert(GmrEntity entity, CancellationToken cancellationToken)
    {
        await dbContext.StartTransaction(cancellationToken);

        var inserted = gmrRepository.Insert(entity);

        var importPreNotificationIdentifiers = await TrackImportPreNotificationUpdate(inserted, cancellationToken);
        InsertResourceEvent(inserted, importPreNotificationIdentifiers, ResourceEventOperations.Created);

        await dbContext.SaveChanges(cancellationToken);

        await dbContext.CommitTransaction(cancellationToken);

        return inserted;
    }

    public async Task<GmrEntity> Update(GmrEntity entity, string etag, CancellationToken cancellationToken)
    {
        await dbContext.StartTransaction(cancellationToken);

        var (_, updated) = await gmrRepository.Update(entity, etag, cancellationToken);

        var importPreNotificationIdentifiers = await TrackImportPreNotificationUpdate(updated, cancellationToken);
        InsertResourceEvent(updated, importPreNotificationIdentifiers, ResourceEventOperations.Updated);

        await dbContext.SaveChanges(cancellationToken);

        await dbContext.CommitTransaction(cancellationToken);

        return updated;
    }

    private void InsertResourceEvent(GmrEntity entity, string[] importPreNotificationIdentifiers, string operation)
    {
        var resourceEvent = resourceEventRepository.Insert(entity.ToResourceEvent(operation));
        resourceEvent.Tags =
        [
            .. entity
                .CustomsDeclarationIdentifiers.Concat(importPreNotificationIdentifiers)
                .Select(x => x.ToLowerInvariant())
                .Distinct(),
        ];
    }

    private async Task<string[]> TrackImportPreNotificationUpdate(GmrEntity entity, CancellationToken cancellationToken)
    {
        if (entity.CustomsDeclarationIdentifiers.Count <= 0)
            return [];

        var identifiers = await customsDeclarationRepository.GetAllImportPreNotificationIdentifiers(
            [.. entity.CustomsDeclarationIdentifiers],
            cancellationToken
        );

        await importPreNotificationRepository.TrackImportPreNotificationUpdate(
            entity,
            [.. identifiers],
            cancellationToken
        );

        return [.. identifiers];
    }
}
