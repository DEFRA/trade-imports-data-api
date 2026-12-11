using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Defra.TradeImportsDataApi.Api.Data;
using Defra.TradeImportsDataApi.Api.Endpoints.RelatedImportDeclarations;
using Defra.TradeImportsDataApi.Data.Entities;
using Defra.TradeImportsDataApi.Domain.Ipaffs;

namespace Defra.TradeImportsDataApi.Api.Services;

public class RelatedImportDeclarationsService(
    ICustomsDeclarationRepository customsDeclarationRepository,
    IImportPreNotificationRepository importPreNotificationRepository,
    IGmrRepository gmrRepository,
    ITracesChedRepository tracesChedRepository,
    IChedReservationRepository chedReservationRepository,
    IIuuNotificationRepository iuuNotificationRepository
) : IRelatedImportDeclarationsService
{
    private readonly ValueTuple<
        CustomsDeclarationEntity[],
        ImportPreNotificationEntity[],
        GmrEntity[],
        ImportPreNotificationEntity[],
        TracesChedEntity[],
        ChedReservationEntity[],
        IuuNotificationEntity[]
    > _empty = new ValueTuple<
        CustomsDeclarationEntity[],
        ImportPreNotificationEntity[],
        GmrEntity[],
        ImportPreNotificationEntity[],
        TracesChedEntity[],
        ChedReservationEntity[],
        IuuNotificationEntity[]
    >([], [], [], [], [], [], []);

    public async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        GmrEntity[] Gmrs,
        ImportPreNotificationEntity[] TransientNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations,
        IuuNotificationEntity[] IuuNotifications
    )> Search(RelatedImportDeclarationsRequest request, CancellationToken cancellationToken)
    {
        var maxDepth = 3;
        if (request.MaxLinkDepth.HasValue)
        {
            maxDepth = request.MaxLinkDepth.Value;
        }

        if (!string.IsNullOrEmpty(request.Ducr))
        {
            var search = request.Ducr.ToLower();
            return await StartFromCustomsDeclaration(x => x.Tags.Contains(search), maxDepth, cancellationToken);
        }

        if (!string.IsNullOrEmpty(request.Mrn))
        {
            var search = request.Mrn.ToLower();
            return await StartFromCustomsDeclaration(x => x.Tags.Contains(search), maxDepth, cancellationToken);
        }

        if (!string.IsNullOrEmpty(request.ChedId))
        {
            return await StartFromImportPreNotification(request.ChedId, maxDepth, cancellationToken);
        }

        if (!string.IsNullOrEmpty(request.GmrId))
        {
            var search = request.GmrId.ToLower();
            return await StartFromGmrId(x => x.Tags.Contains(search), cancellationToken);
        }

        if (!string.IsNullOrEmpty(request.VrnOrTrn))
        {
            var search = request.VrnOrTrn.ToLower();
            return await StartFromGmrVrnOrTrn(x => x.Tags.Contains(search), cancellationToken);
        }

        if (!string.IsNullOrEmpty(request.Iuu))
        {
            return await StartFromIuu(request.Iuu, maxDepth, cancellationToken);
        }

        return _empty;
    }

    [ExcludeFromCodeCoverage]
    private async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        GmrEntity[] Gmrs,
        ImportPreNotificationEntity[] TransientNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations,
        IuuNotificationEntity[] IuuNotifications
    )> StartFromCustomsDeclaration(
        Expression<Func<CustomsDeclarationEntity, bool>> predicate,
        int maxDepth,
        CancellationToken cancellationToken
    )
    {
        var customsDeclarations = await customsDeclarationRepository.GetAll(predicate, cancellationToken);

        if (customsDeclarations is null || customsDeclarations.Count == 0)
        {
            return _empty;
        }

        var identifiers = customsDeclarations.SelectMany(x => x.ImportPreNotificationIdentifiers).ToArray();
        var fullCheds = identifiers
            .Where(x => new ChedIdReference(x).IsValid())
            .SelectMany(x => new[] { x, $"{x}V", $"{x}R" })
            .ToArray();
        var shortCheds = identifiers.Where(x => !new ChedIdReference(x).IsValid()).ToArray();
        var notifications = await importPreNotificationRepository.GetAll(shortCheds, cancellationToken);
        var cheds = await tracesChedRepository.GetAll(fullCheds, cancellationToken);

        var reservations = await chedReservationRepository.GetByChedIds(
            cheds.Select(x => x.Id).ToArray(),
            cancellationToken
        );

        //put this line behind a feature flag that needs to be opt-in to
        var transientNotifications = await importPreNotificationRepository.GetAllByTags(
            customsDeclarations.Select(x => x.Id.ToLower()).ToArray(),
            cancellationToken
        );

        transientNotifications = transientNotifications
            .Where(notification => notifications.All(x => x.Id != notification.Id))
            .ToList();

        var result = await IncludeIndirectLinks(
            new ValueTuple<
                CustomsDeclarationEntity[],
                ImportPreNotificationEntity[],
                TracesChedEntity[],
                ChedReservationEntity[]
            >(
                customsDeclarations.DistinctBy(x => x.Id).ToArray(),
                notifications.DistinctBy(x => x.Id).ToArray(),
                cheds.DistinctBy(x => x.Id).ToArray(),
                reservations.DistinctBy(x => x.Id).ToArray()
            ),
            0,
            maxDepth,
            cancellationToken
        );

        var allRelatedCustomsDeclarationIdentifiers = result.CustomsDeclarations.Select(x => x.Id);
        var gmrs = await gmrRepository.GetAll(allRelatedCustomsDeclarationIdentifiers.ToArray(), cancellationToken);
        var iuuNotifications = await GetIuuNotifications(result.CustomsDeclarations, cancellationToken);

        return new ValueTuple<
            CustomsDeclarationEntity[],
            ImportPreNotificationEntity[],
            GmrEntity[],
            ImportPreNotificationEntity[],
            TracesChedEntity[],
            ChedReservationEntity[],
            IuuNotificationEntity[]
        >(
            result.CustomsDeclarations,
            result.ImportPreNotifications,
            gmrs.ToArray(),
            transientNotifications.ToArray(),
            result.Cheds,
            result.Reservations,
            iuuNotifications
        );
    }

    private async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        GmrEntity[] Gmrs,
        ImportPreNotificationEntity[] TransientNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations,
        IuuNotificationEntity[] IuuNotifications
    )> StartFromImportPreNotification(string chedId, int maxDepth, CancellationToken cancellationToken)
    {
        var chedRef = new ChedIdReference(chedId);
        List<TracesChedEntity> cheds = [];

        ImportPreNotificationEntity[] preNotifications = [];
        string cdLookup = chedId;

        if (chedRef.IsValid())
        {
            cheds = await tracesChedRepository.GetAll([chedId, $"{chedId}V", $"{chedId}R"], cancellationToken);
        }

        if (cheds.Count == 0)
        {
            var identifier = chedRef.GetIdentifier();
            cdLookup = identifier;
            var notification = await importPreNotificationRepository.GetByCustomsDeclarationIdentifier(
                identifier,
                cancellationToken
            );

            if (notification == null)
            {
                return _empty;
            }

            preNotifications = [notification];
        }

        var customsDeclarations = await customsDeclarationRepository.GetAll(cdLookup, cancellationToken);

        var reservations = await chedReservationRepository.GetByChedIds(
            cheds.Select(x => x.Id).ToArray(),
            cancellationToken
        );

        var result = await IncludeIndirectLinks(
            new ValueTuple<
                CustomsDeclarationEntity[],
                ImportPreNotificationEntity[],
                TracesChedEntity[],
                ChedReservationEntity[]
            >(
                customsDeclarations.DistinctBy(x => x.Id).ToArray(),
                preNotifications.DistinctBy(x => x.Id).ToArray(),
                cheds.DistinctBy(x => x.Id).ToArray(),
                reservations.DistinctBy(x => x.Id).ToArray()
            ),
            0,
            maxDepth,
            cancellationToken
        );

        var allRelatedCustomsDeclarationIdentifiers = result.CustomsDeclarations.Select(x => x.Id);
        var gmrs = await gmrRepository.GetAll(allRelatedCustomsDeclarationIdentifiers.ToArray(), cancellationToken);
        var iuuNotifications = await GetIuuNotifications(result.CustomsDeclarations, cancellationToken);

        return new ValueTuple<
            CustomsDeclarationEntity[],
            ImportPreNotificationEntity[],
            GmrEntity[],
            ImportPreNotificationEntity[],
            TracesChedEntity[],
            ChedReservationEntity[],
            IuuNotificationEntity[]
        >(
            result.CustomsDeclarations,
            result.ImportPreNotifications,
            gmrs.ToArray(),
            [],
            result.Cheds,
            result.Reservations,
            iuuNotifications
        );
    }

    private async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        GmrEntity[] Gmrs,
        ImportPreNotificationEntity[] TransientNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations,
        IuuNotificationEntity[] IuuNotifications
    )> StartFromGmrId(Expression<Func<GmrEntity, bool>> predicate, CancellationToken cancellationToken)
    {
        var gmr = await gmrRepository.Get(predicate, cancellationToken);
        if (gmr == null)
        {
            return _empty;
        }

        var customsDeclarations = await customsDeclarationRepository.GetAll(
            x => gmr.CustomsDeclarationIdentifiers.Contains(x.Id),
            cancellationToken
        );
        var iuuNotifications = await GetIuuNotifications(customsDeclarations, cancellationToken);

        return new ValueTuple<
            CustomsDeclarationEntity[],
            ImportPreNotificationEntity[],
            GmrEntity[],
            ImportPreNotificationEntity[],
            TracesChedEntity[],
            ChedReservationEntity[],
            IuuNotificationEntity[]
        >([.. customsDeclarations], [], [gmr], [], [], [], iuuNotifications);
    }

    private async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        GmrEntity[] Gmrs,
        ImportPreNotificationEntity[] TransientNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations,
        IuuNotificationEntity[] IuuNotifications
    )> StartFromGmrVrnOrTrn(Expression<Func<GmrEntity, bool>> predicate, CancellationToken cancellationToken)
    {
        var gmrs = await gmrRepository.GetAll(predicate, cancellationToken);
        if (gmrs.Count == 0)
        {
            return _empty;
        }

        var customsDeclarationIdentifiers = gmrs.SelectMany(x => x.CustomsDeclarationIdentifiers).ToList();

        var customsDeclarations = await customsDeclarationRepository.GetAll(
            x => customsDeclarationIdentifiers.Contains(x.Id),
            cancellationToken
        );
        var iuuNotifications = await GetIuuNotifications(customsDeclarations, cancellationToken);

        return new ValueTuple<
            CustomsDeclarationEntity[],
            ImportPreNotificationEntity[],
            GmrEntity[],
            ImportPreNotificationEntity[],
            TracesChedEntity[],
            ChedReservationEntity[],
            IuuNotificationEntity[]
        >([.. customsDeclarations], [], [.. gmrs], [], [], [], iuuNotifications);
    }

    private async Task<IuuNotificationEntity[]> GetIuuNotifications(
        IEnumerable<CustomsDeclarationEntity> customsDeclarations,
        CancellationToken cancellationToken
    )
    {
        var identifiers = customsDeclarations
            .SelectMany(x => x.IuuNotificationIdentifiers)
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct()
            .ToArray();

        var iuuNotifications = await iuuNotificationRepository.GetAll(identifiers, cancellationToken);

        return iuuNotifications.DistinctBy(x => x.Id).ToArray();
    }

    private async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        GmrEntity[] Gmrs,
        ImportPreNotificationEntity[] TransientNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations,
        IuuNotificationEntity[] IuuNotifications
    )> StartFromIuu(string iuuId, int maxDepth, CancellationToken cancellationToken)
    {
        var iuu = await iuuNotificationRepository.Get(iuuId, cancellationToken);
        if (iuu is null)
        {
            return _empty;
        }

        var result = await StartFromCustomsDeclaration(
            x => x.IuuNotificationIdentifiers.Contains(iuuId),
            maxDepth,
            cancellationToken
        );

        if (result.CustomsDeclarations.Length == 0)
        {
            return _empty with { Item7 = [iuu] };
        }

        return result;
    }

    private async Task<(
        CustomsDeclarationEntity[] CustomsDeclarations,
        ImportPreNotificationEntity[] ImportPreNotifications,
        TracesChedEntity[] Cheds,
        ChedReservationEntity[] Reservations
    )> IncludeIndirectLinks(
        (
            CustomsDeclarationEntity[] CustomsDeclarations,
            ImportPreNotificationEntity[] ImportPreNotifications,
            TracesChedEntity[] Cheds,
            ChedReservationEntity[] Reservations
        ) data,
        int currentDepth,
        int maxDepth,
        CancellationToken cancellationToken
    )
    {
        if (currentDepth >= maxDepth)
        {
            return data;
        }

        var customsDeclarations = data.CustomsDeclarations.ToList();
        var customsDeclarationIds = customsDeclarations.Select(x => x.Id);
        var importPreNotifications = data.ImportPreNotifications.ToList();
        var importPreNotificationIds = importPreNotifications.Select(x => x.Id);
        var cheds = data.Cheds.ToList();
        var reservations = data.Reservations.ToList();

        var identifiers = data
            .CustomsDeclarations.SelectMany(x => x.ImportPreNotificationIdentifiers)
            .Union(data.ImportPreNotifications.Select(x => x.CustomsDeclarationIdentifier))
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct()
            .ToList();

        var fullCheds = identifiers
            .Where(x => new ChedIdReference(x).IsValid())
            .SelectMany(x => new[] { x, $"{x}V", $"{x}R" })
            .ToList();
        var shortCheds = identifiers.Where(x => !new ChedIdReference(x).IsValid()).ToList();

        if (fullCheds.Count != 0)
        {
            var foundCheds = await tracesChedRepository.GetAll(fullCheds.ToArray(), cancellationToken);

            shortCheds.AddRange(
                foundCheds.Where(x => !fullCheds.Contains(x.Id)).Select(x => new ChedIdReference(x.Id).GetIdentifier())
            );

            cheds.AddRange(foundCheds);

            customsDeclarations.AddRange(
                await customsDeclarationRepository.GetAll(
                    x =>
                        x.ImportPreNotificationIdentifiers.Any(y => fullCheds.Contains(y))
                        && !customsDeclarationIds.Contains(x.Id),
                    cancellationToken
                )
            );

            reservations.AddRange(await chedReservationRepository.GetByChedIds(fullCheds.ToArray(), cancellationToken));
        }

        if (shortCheds.Count != 0)
        {
            importPreNotifications.AddRange(
                await importPreNotificationRepository.GetAll(
                    x =>
                        identifiers.Contains(x.CustomsDeclarationIdentifier)
                        && !importPreNotificationIds.Contains(x.Id),
                    cancellationToken
                )
            );

            importPreNotifications.RemoveAll(x =>
                cheds.Exists(ched => ched.Id == x.ImportPreNotification.ReferenceNumber)
            );

            // Only link declarations via short identifiers that resolved to a real IPAFFS notification.
            // A short identifier on its own is ambiguous for TRACES CHEDs, where the number is only unique
            // together with the CHED type and country.
            var loadedShortCheds = importPreNotifications
                .Select(x => x.CustomsDeclarationIdentifier)
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct()
                .ToList();

            if (loadedShortCheds.Count != 0)
            {
                customsDeclarations.AddRange(
                    await customsDeclarationRepository.GetAll(
                        x =>
                            x.ImportPreNotificationIdentifiers.Any(y => loadedShortCheds.Contains(y))
                            && !customsDeclarationIds.Contains(x.Id),
                        cancellationToken
                    )
                );
            }
        }

        var response = new ValueTuple<
            CustomsDeclarationEntity[],
            ImportPreNotificationEntity[],
            TracesChedEntity[],
            ChedReservationEntity[]
        >(
            customsDeclarations.DistinctBy(x => x.Id).ToArray(),
            importPreNotifications.DistinctBy(x => x.Id).ToArray(),
            cheds.DistinctBy(x => x.Id).ToArray(),
            reservations.DistinctBy(x => x.Id).ToArray()
        );

        // bail out of the recursive loop if there are no records loaded
        if (
            response.Item1.Length == data.CustomsDeclarations.Length
            && response.Item2.Length == data.ImportPreNotifications.Length
            && response.Item3.Length == data.Cheds.Length
        )
        {
            return response;
        }

        return await IncludeIndirectLinks(
            new ValueTuple<
                CustomsDeclarationEntity[],
                ImportPreNotificationEntity[],
                TracesChedEntity[],
                ChedReservationEntity[]
            >(
                customsDeclarations.DistinctBy(x => x.Id).ToArray(),
                importPreNotifications.DistinctBy(x => x.Id).ToArray(),
                cheds.DistinctBy(x => x.Id).ToArray(),
                reservations.DistinctBy(x => x.Id).ToArray()
            ),
            currentDepth + 1,
            maxDepth,
            cancellationToken
        );
    }
}
