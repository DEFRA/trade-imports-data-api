using Defra.TradeImportsDataApi.Api.Client;
using Defra.TradeImportsDataApi.Data.Entities;
using Defra.TradeImportsDataApi.Domain.CustomsDeclaration;
using Defra.TradeImportsDataApi.Domain.Events;
using Defra.TradeImportsDataApi.Domain.Gvms;
using Defra.TradeImportsDataApi.Testing;
using FluentAssertions;

namespace Defra.TradeImportsDataApi.Api.IntegrationTests.Endpoints;

public class GmrTests : IntegrationTestBase
{
    [Fact]
    public async Task WhenDoesNotExist_ShouldCreateAndRead()
    {
        var client = CreateDataApiClient();
        var gmrId = Guid.NewGuid().ToString("N");

        var result = await client.GetGmr(gmrId, CancellationToken.None);
        result.Should().BeNull();

        await client.PutGmr(gmrId, new Gmr { Id = gmrId }, null, CancellationToken.None);

        result = await client.GetGmr(gmrId, CancellationToken.None);
        result.Should().NotBeNull();
    }

    [Fact]
    public async Task WhenExists_ShouldUpdate()
    {
        var client = CreateDataApiClient();
        var gmrId = Guid.NewGuid().ToString("N");

        var result = await client.GetGmr(gmrId, CancellationToken.None);
        result.Should().BeNull();

        await client.PutGmr(gmrId, new Gmr { Id = gmrId, State = "OPEN" }, null, CancellationToken.None);

        result = await client.GetGmr(gmrId, CancellationToken.None);
        result.Should().NotBeNull();
        result.Gmr.State.Should().Be("OPEN");
        result.Created.Should().BeAfter(DateTime.MinValue);
        result.Updated.Should().BeAfter(DateTime.MinValue);

        await client.PutGmr(gmrId, new Gmr { Id = gmrId, State = "COMPLETED" }, result.ETag, CancellationToken.None);

        var result2 = await client.GetGmr(gmrId, CancellationToken.None);
        result2.Should().NotBeNull();
        result2.Gmr.State.Should().Be("COMPLETED");
        result2.Created.Should().Be(result.Created);
        result2.Updated.Should().BeAfter(result.Updated);
    }

    [Fact]
    public async Task WhenCreatedThenUpdated_ItShouldHaveStoredTwoEvents_AndNotPublishedThem()
    {
        var client = CreateDataApiClient();
        var httpClient = CreateHttpClient();
        var gmrId = Guid.NewGuid().ToString("N");
        var mrn = CreateMrn();

        await CreateGmr(client, gmrId, mrn, "OPEN");
        var gmr = await client.GetGmr(gmrId, CancellationToken.None);
        gmr.Should().NotBeNull();
        await CreateGmr(client, gmrId, mrn, "COMPLETED", gmr!.ETag);

        var resourceEvents = await httpClient.GetFromJsonAsyncSafe<ResourceEventEntity[]>(
            Testing.Endpoints.ResourceEvents.GetAll(mrn)
        );
        var gmrEvents = resourceEvents.Where(x => x.ResourceType == "Gmr").ToArray();

        gmrEvents.Should().HaveCount(2);
        gmrEvents
            .Select(x => x.Operation)
            .Should()
            .BeEquivalentTo(ResourceEventOperations.Created, ResourceEventOperations.Updated);
        gmrEvents
            .Should()
            .OnlyContain(x => x.ResourceId == gmrId && x.Published == null && x.Tags.Contains(mrn.ToLowerInvariant()));

        var unpublishedEvents = await httpClient.GetFromJsonAsyncSafe<ResourceEventEntity[]>(
            Testing.Endpoints.ResourceEvents.Unpublished(mrn)
        );
        unpublishedEvents.Where(x => x.ResourceType == "Gmr").Should().HaveCount(2);
    }

    [Fact]
    public async Task WhenLinkedByChed_ResourceEvents_ShouldIncludeGmrEvent()
    {
        var client = CreateDataApiClient();
        var httpClient = CreateHttpClient();
        var gmrId = Guid.NewGuid().ToString("N");
        var mrn = CreateMrn();
        var (chedRef, chedId) = ImportPreNotificationIdGenerator.GenerateReturnId();

        await CreateCustomsDeclaration(client, mrn, chedRef);
        await CreateGmr(client, gmrId, mrn, "OPEN");

        var resourceEvents = await httpClient.GetFromJsonAsyncSafe<ResourceEventEntity[]>(
            Testing.Endpoints.ResourceEvents.GetAll(chedRef)
        );
        var gmrEvents = resourceEvents.Where(x => x.ResourceType == "Gmr").ToArray();

        gmrEvents.Should().ContainSingle();
        gmrEvents[0].ResourceId.Should().Be(gmrId);
        gmrEvents[0].Operation.Should().Be(ResourceEventOperations.Created);
        gmrEvents[0].Published.Should().BeNull();
        gmrEvents[0].Tags.Should().Contain([mrn.ToLowerInvariant(), chedId]);
    }

    [Fact]
    public async Task WhenLocalDateTime_ShouldBePreserved()
    {
        var client = CreateDataApiClient();
        var gmrId = Guid.NewGuid().ToString("N");

        // Given an Unspecified date time i.e. local, we expect the value to be stored and
        // not altered when saved to Mongo. See DomainClassMapConfiguration and JSON converter
        // UnknownTimeZoneDateTimeJsonConverter on Domain types where used.

        // The example below is one of several usages and captures the behaviour, not all usages
        var dateTime = new DateTime(2025, 4, 11, 14, 17, 0, DateTimeKind.Unspecified);
        await client.PutGmr(
            gmrId,
            new Gmr { PlannedCrossing = new PlannedCrossing { DepartsAt = dateTime } },
            etag: null,
            CancellationToken.None
        );

        var result = await client.GetGmr(gmrId, CancellationToken.None);
        result.Should().NotBeNull();
        result.Gmr.PlannedCrossing?.DepartsAt.Should().Be(dateTime);
        result.Gmr.PlannedCrossing?.DepartsAt!.Value.Kind.Should().Be(dateTime.Kind);
    }

    private static string CreateMrn() => $"26GB{Guid.NewGuid().ToString("N")[..14]}".ToUpperInvariant();

    private static async Task CreateGmr(
        TradeImportsDataApiClient client,
        string gmrId,
        string mrn,
        string state,
        string? etag = null
    )
    {
        await client.PutGmr(
            gmrId,
            new Gmr
            {
                Id = gmrId,
                State = state,
                Declarations = new Declarations { Customs = [new Customs { Id = mrn }] },
            },
            etag,
            CancellationToken.None
        );
    }

    private static async Task CreateCustomsDeclaration(TradeImportsDataApiClient client, string mrn, string chedRef)
    {
        await client.PutCustomsDeclaration(
            mrn,
            new CustomsDeclaration
            {
                ClearanceRequest = new ClearanceRequest
                {
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentReference = new ImportDocumentReference(chedRef),
                                    DocumentCode = "C640",
                                },
                            ],
                        },
                    ],
                },
            },
            null,
            CancellationToken.None
        );
    }
}
