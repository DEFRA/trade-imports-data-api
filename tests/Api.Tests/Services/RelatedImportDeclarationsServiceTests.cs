using Defra.TradeImportsDataApi.Api.Data;
using Defra.TradeImportsDataApi.Api.Endpoints.RelatedImportDeclarations;
using Defra.TradeImportsDataApi.Api.Services;
using Defra.TradeImportsDataApi.Api.Tests.Utils.InMemoryData;
using Defra.TradeImportsDataApi.Data.Entities;
using Defra.TradeImportsDataApi.Domain.CustomsDeclaration;
using Defra.TradeImportsDataApi.Domain.Gvms;
using Defra.TradeImportsDataApi.Domain.Ipaffs;
using Defra.TradeImportsDataApi.Domain.Iuu;
using Defra.TradeImportsDataApi.Domain.Traces;
using FluentAssertions;
using Trade.Gateway.Api.Contract.Certificate;

namespace Defra.TradeImportsDataApi.Api.Tests.Services;

public class RelatedImportDeclarationsServiceTests
{
    [Fact]
    public async Task GivenSearchNothing_ThenShouldReturnEmpty()
    {
        var memoryDbContext = new MemoryDbContext();
        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(new RelatedImportDeclarationsRequest(), CancellationToken.None);

        response.ImportPreNotifications.Length.Should().Be(0);
        response.CustomsDeclarations.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
        response.IuuNotifications.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenMrnExists_AndNoNotificationsExist_ThenShouldReturn()
    {
        const string mrn = "mrn";
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn,
                ImportPreNotificationIdentifiers = ["123"],
                ClearanceRequest = new ClearanceRequest(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(new RelatedImportDeclarationsRequest { Mrn = mrn }, CancellationToken.None);

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenMrnExists_AndIdentifiersMatchesAnotherMrn_ThenShouldReturn()
    {
        const string mrn1 = "mrn1";
        const string mrn2 = "mrn2";
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn1,
                ImportPreNotificationIdentifiers = [""],
                ClearanceRequest = new ClearanceRequest(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );
        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn2,
                ImportPreNotificationIdentifiers = [""],
                ClearanceRequest = new ClearanceRequest(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = mrn1 },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenMrnExists_AndNotificationsExist_ThenShouldReturn()
    {
        const string mrn = "24GBBGBKCDMS354001";
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn,
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = "CHEDA.GB.2025.1234567",
                CustomsDeclarationIdentifier = "1234567",
                ImportPreNotification = new ImportPreNotification()
                {
                    ExternalReferences = [new ExternalReference() { System = "NCTS", Reference = mrn }],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(new RelatedImportDeclarationsRequest { Mrn = mrn }, CancellationToken.None);

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenMrnExists_And_GmrExists_ThenShouldReturn()
    {
        const string mrn1 = "mrn1";
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn1,
                ImportPreNotificationIdentifiers = [""],
                ClearanceRequest = new ClearanceRequest(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );
        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn1"]));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = mrn1 },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(1);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenMrnExists_And_RelatedMrnExists_And_GmrExistsOnRelatedMrn_ThenShouldReturn()
    {
        const string mrn1 = "mrn1";
        const string mrn2 = "mrn2";
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn1,
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn2,
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = "CHEDA.GB.2025.1234567",
                CustomsDeclarationIdentifier = "1234567",
                ImportPreNotification = new ImportPreNotification(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn2"]));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = mrn1 },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(2);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(1);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenMrnExists_And_RelatedTracesChedExists_ThenShouldReturn()
    {
        const string mrn1 = "mrn1";
        const string mrn2 = "mrn2";
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn1,
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = mrn2,
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.TracesCheds.AddTestData(
            new TracesChedEntity
            {
                Id = "CHEDA.GB.2025.1234567",
                Ched = new DefraUNVTDCHEDProfile()
                {
                    ExchangedDocument = new ExchangedDocument() { Identifier = "CHEDA.GB.2025.1234567" },
                    SpecifiedConsignment = new Consignment(),
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn2"]));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = mrn1 },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(2);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Cheds.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(1);
    }

    [Fact]
    public async Task GivenSearchByDucr_WhenDucrExists_AndNoNotificationsExist_ThenShouldReturn()
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = "mrn",
                ImportPreNotificationIdentifiers = ["123"],
                ClearanceRequest = new ClearanceRequest { DeclarationUcr = "ducr123" },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Ducr = "ducr123" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByDucr_WhenDucrExists_AndNotificationsExist_ThenShouldReturn()
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = "mrn",
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = "CHEDA.GB.2025.1234567",
                CustomsDeclarationIdentifier = "1234567",
                ImportPreNotification = new ImportPreNotification(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Ducr = "ducr123" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByDucr_WhenDucrExists_And_GmrExists_ThenShouldReturn()
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = "mrn",
                ImportPreNotificationIdentifiers = ["123"],
                ClearanceRequest = new ClearanceRequest { DeclarationUcr = "ducr123" },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn"]));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Ducr = "ducr123" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(1);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(1);
    }

    [Fact]
    public async Task GivenSearchByDucr_WhenDucrExists_And_RelatedMrnExists_And_GmrExistsOnRelatedMrn_ThenShouldReturn()
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = "mrn",
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr123",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.CustomsDeclarations.AddTestData(
            new CustomsDeclarationEntity
            {
                Id = "mrn2",
                ImportPreNotificationIdentifiers = ["1234567"],
                ClearanceRequest = new ClearanceRequest
                {
                    DeclarationUcr = "ducr456",
                    Commodities =
                    [
                        new Commodity
                        {
                            Documents =
                            [
                                new ImportDocument
                                {
                                    DocumentCode = "C640",
                                    DocumentReference = new ImportDocumentReference("CHEDA.GB.2025.1234567"),
                                },
                            ],
                        },
                    ],
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = "CHEDA.GB.2025.1234567",
                CustomsDeclarationIdentifier = "1234567",
                ImportPreNotification = new ImportPreNotification(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn2"]));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Ducr = "ducr123" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(2);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(1);
    }

    [Theory]
    [InlineData("CHEDA.GB.2025.1234567")]
    [InlineData("2025.1234567")]
    [InlineData("20251234567")]
    [InlineData("1234567")]
    public async Task GivenSearchByChedId_WhenExists_AndNoCustomDeclarationsExist_ThenShouldReturn(string searchChedId)
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = "CHEDA.GB.2025.1234567",
                CustomsDeclarationIdentifier = "1234567",
                ImportPreNotification = new ImportPreNotification(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = searchChedId },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(0);
    }

    [Theory]
    [InlineData("CHEDP.GB.2025.1234567")]
    public async Task GivenSearchByTracesChedId_WhenExists_AndNoCustomDeclarationsExist_ThenShouldReturn(
        string searchChedId
    )
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.TracesCheds.AddTestData(
            new TracesChedEntity
            {
                Id = searchChedId,
                Ched = new DefraUNVTDCHEDProfile()
                {
                    ExchangedDocument = new ExchangedDocument() { Identifier = searchChedId },
                    SpecifiedConsignment = new Consignment(),
                },
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = searchChedId },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Cheds.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(0);
    }

    [Theory]
    [InlineData("CHEDA.GB.2025.1234567R")]
    [InlineData("2025.1234567R")]
    [InlineData("20251234567R")]
    [InlineData("1234567R")]
    public async Task GivenSearchByChedId_WithSplitConsignmentRejected_WhenExists_AndNoCustomDeclarationsExist_ThenShouldReturn(
        string searchChedId
    )
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = searchChedId,
                CustomsDeclarationIdentifier = "1234567R",
                ImportPreNotification = new ImportPreNotification(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = searchChedId },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(0);
    }

    [Theory]
    [InlineData("CHEDA.GB.2025.1234567V")]
    [InlineData("2025.1234567V")]
    [InlineData("20251234567V")]
    [InlineData("1234567V")]
    public async Task GivenSearchByChedId_WithSplitConsignmentValidated_WhenExists_AndNoCustomDeclarationsExist_ThenShouldReturn(
        string searchChedId
    )
    {
        var memoryDbContext = new MemoryDbContext();

        memoryDbContext.ImportPreNotifications.AddTestData(
            new ImportPreNotificationEntity
            {
                Id = searchChedId,
                CustomsDeclarationIdentifier = "1234567V",
                ImportPreNotification = new ImportPreNotification(),
                Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = searchChedId },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(1);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByChedId_WhenNotExists_ThenShouldReturnEmpty()
    {
        var memoryDbContext = new MemoryDbContext();

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = "1234567" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByChedId_WhenExists_AndHasIndirectNotification_ThenIndirectNotificationShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = "1234510" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(3);
        response.ImportPreNotifications.Length.Should().Be(4);
        response.Gmrs.Length.Should().Be(3);
    }

    [Fact]
    public async Task GivenSearchByChedId_WhenExists_AndHasIndirectNotification_AndHasMaxDepth_ThenIndirectNotificationShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = "1234510", MaxLinkDepth = 1 },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(2);
        response.ImportPreNotifications.Length.Should().Be(2);
        response.Gmrs.Length.Should().Be(3);
    }

    [Theory]
    [InlineData("gmr1", 2)]
    [InlineData("gmr2", 2)]
    [InlineData("gmr3", 1)]
    public async Task GivenSearchByGmrId_WhenExists_ThenShouldReturn(string gmrId, int customsDeclarationsCount)
    {
        var memoryDbContext = new MemoryDbContext();
        InsertTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { GmrId = gmrId },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(customsDeclarationsCount);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(1);
    }

    [Fact]
    public async Task GivenSearchByGmrId_WhenNotExists_ThenShouldReturnEmpty()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { GmrId = "not-exists" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
    }

    [Theory]
    [InlineData("TEST 123", 3)]
    [InlineData("321 TEST", 3)]
    public async Task GivenSearchByVrn_WhenExists_ThenShouldReturn(string gmrId, int customsDeclarationsCount)
    {
        var memoryDbContext = new MemoryDbContext();
        InsertTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { VrnOrTrn = gmrId },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(customsDeclarationsCount);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(3);
    }

    [Fact]
    public async Task GivenSearchByVrn_WhenNotExists_ThenShouldReturnEmpty()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { VrnOrTrn = "TEST321" },
            CancellationToken.None
        );

        response.Should().NotBeNull();
        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenIuuNotificationLinked_ThenIuuNotificationShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = "mrn3" },
            CancellationToken.None
        );

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo("mrn3");
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference3);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenIuuNotificationLinkedToRelatedMrn_ThenIuuNotificationsShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = "mrn1" },
            CancellationToken.None
        );

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo("mrn1", "mrn2");
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1, IuuReference2);
    }

    [Fact]
    public async Task GivenSearchByDucr_WhenIuuNotificationLinked_ThenIuuNotificationShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Ducr = "ducr3" },
            CancellationToken.None
        );

        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference3);
    }

    [Fact]
    public async Task GivenSearchByChedId_WhenIuuNotificationLinkedToCustomsDeclaration_ThenIuuNotificationsShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { ChedId = "CHEDA.GB.2025.1234567" },
            CancellationToken.None
        );

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo("mrn1", "mrn2");
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1, IuuReference2);
    }

    [Fact]
    public async Task GivenSearchByGmrId_WhenIuuNotificationLinkedToCustomsDeclaration_ThenIuuNotificationsShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { GmrId = "gmr1" },
            CancellationToken.None
        );

        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1, IuuReference3);
    }

    [Fact]
    public async Task GivenSearchByVrn_WhenIuuNotificationLinkedToCustomsDeclaration_ThenIuuNotificationsShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { VrnOrTrn = "TEST 123" },
            CancellationToken.None
        );

        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1, IuuReference3);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenIuuNotificationSharedByCustomsDeclarations_ThenIuuNotificationReturnedOnce()
    {
        var memoryDbContext = new MemoryDbContext();
        memoryDbContext.ImportPreNotifications.AddTestData(CreateImportPreNotification("CHEDA.GB.2025.1234567"));
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn1", ["1234567"], [IuuReference1]));
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn2", ["1234567"], [IuuReference1]));
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference1));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = "mrn1" },
            CancellationToken.None
        );

        response.CustomsDeclarations.Length.Should().Be(2);
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenIuuNotificationIdentifierHasNoIuuNotification_ThenNoIuuNotificationsReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn1", [], [IuuReference1]));
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference2));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = "mrn1" },
            CancellationToken.None
        );

        response.CustomsDeclarations.Length.Should().Be(1);
        response.IuuNotifications.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenIuuNotificationLinked_ThenShouldReturn()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = IuuReference3 },
            CancellationToken.None
        );

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo("mrn3");
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Select(x => x.Id).Should().BeEquivalentTo("gmr1");
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference3);
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenIuuNotificationLinkedToRelatedMrn_ThenRelatedShouldBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = IuuReference1 },
            CancellationToken.None
        );

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo("mrn1", "mrn2");
        response.ImportPreNotifications.Select(x => x.Id).Should().BeEquivalentTo("CHEDA.GB.2025.1234567");
        response.Gmrs.Select(x => x.Id).Should().BeEquivalentTo("gmr1");
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1, IuuReference2);
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenIuuNotificationLinkedToRelatedMrn_AndMaxDepthIsZero_ThenRelatedShouldNotBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = IuuReference1, MaxLinkDepth = 0 },
            CancellationToken.None
        );

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo("mrn1");
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference1);
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenIuuNotificationExists_AndNoCustomsDeclarationsLinked_ThenShouldReturnOnlyIuu()
    {
        var memoryDbContext = new MemoryDbContext();
        InsertIuuTestData(memoryDbContext);

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = "IUU.FR.2026.9999999" },
            CancellationToken.None
        );

        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
        response.TransientNotifications.Length.Should().Be(0);
        response.Cheds.Length.Should().Be(0);
        response.Reservations.Length.Should().Be(0);
        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo("IUU.FR.2026.9999999");
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenOnlyIuuNotificationExists_ThenShouldReturnOnlyIuu()
    {
        var memoryDbContext = new MemoryDbContext();
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference1));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = IuuReference1 },
            CancellationToken.None
        );

        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
        response.TransientNotifications.Length.Should().Be(0);
        response.Cheds.Length.Should().Be(0);
        response.Reservations.Length.Should().Be(0);
        response.IuuNotifications.Should().ContainSingle().Which.Id.Should().Be(IuuReference1);
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenOnlyIuuNotificationExists_ThenOtherIuuNotificationsShouldNotBeReturned()
    {
        var memoryDbContext = new MemoryDbContext();
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference1));
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference2));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = IuuReference2 },
            CancellationToken.None
        );

        response.IuuNotifications.Select(x => x.Id).Should().BeEquivalentTo(IuuReference2);
    }

    [Fact]
    public async Task GivenSearchByIuu_WhenIuuNotificationNotExists_ThenShouldReturnEmpty()
    {
        var memoryDbContext = new MemoryDbContext();
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn1", [], [IuuReference1]));

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Iuu = IuuReference1 },
            CancellationToken.None
        );

        response.CustomsDeclarations.Length.Should().Be(0);
        response.ImportPreNotifications.Length.Should().Be(0);
        response.Gmrs.Length.Should().Be(0);
        response.IuuNotifications.Length.Should().Be(0);
    }

    [Fact]
    public async Task GivenSearchByMrn_WhenTracesChedsShareNumberButDifferInType_ThenUnrelatedChedShouldNotBeReturned()
    {
        // TRACES CHED references are unique by type + country + year + number, so these are two
        // completely unrelated notifications that happen to share the number 0000235.
        const string chedPp = "CHEDPP.XI.2026.0000235";
        const string chedA = "CHEDA.XI.2026.0000235";
        const string searchedMrn = "26GB1KYFB2SKK69NX7";
        const string unrelatedMrn = "24GBBGBKCDMS763101";

        var memoryDbContext = new MemoryDbContext();

        // OnSave() populates ImportPreNotificationIdentifiers the same way production does:
        //   searchedMrn  -> ["0000235", "CHEDPP.XI.2026.0000235"]
        //   unrelatedMrn -> ["0000235", "CHEDA.XI.2026.0000235"]
        // Note the shared short identifier "0000235".
        var searched = CreateCustomsDeclarationFromDocument(searchedMrn, "C085", chedPp);
        var unrelated = CreateCustomsDeclarationFromDocument(unrelatedMrn, "C640", chedA);

        memoryDbContext.CustomsDeclarations.AddTestData(searched);
        memoryDbContext.CustomsDeclarations.AddTestData(unrelated);

        memoryDbContext.TracesCheds.AddTestData(CreateTracesChed(chedPp));
        memoryDbContext.TracesCheds.AddTestData(CreateTracesChed(chedA));

        memoryDbContext.ChedReservations.AddTestData(
            new ChedReservationEntity
            {
                Id = $"{chedA}_{unrelatedMrn}",
                Reservation = new Reservation
                {
                    ChedId = chedA,
                    Mrn = unrelatedMrn,
                    Status = ReservationStatus.Consumed,
                    Timestamp = new DateTime(2026, 11, 30, 15, 3, 17, DateTimeKind.Utc),
                    Commodities = [],
                },
                Created = new DateTime(2026, 11, 30, 15, 2, 2, DateTimeKind.Utc),
                Updated = new DateTime(2026, 11, 30, 15, 3, 18, DateTimeKind.Utc),
                ETag = "etag",
            }
        );

        var subject = CreateSubject(memoryDbContext);

        var response = await subject.Search(
            new RelatedImportDeclarationsRequest { Mrn = searchedMrn },
            CancellationToken.None
        );

        // Sanity check of the precondition that causes the bug
        searched.ImportPreNotificationIdentifiers.Should().BeEquivalentTo("0000235", chedPp);
        unrelated.ImportPreNotificationIdentifiers.Should().BeEquivalentTo("0000235", chedA);

        response.CustomsDeclarations.Select(x => x.Id).Should().BeEquivalentTo(searchedMrn);
        response.Cheds.Select(x => x.Id).Should().BeEquivalentTo(chedPp);
        response.Reservations.Should().BeEmpty();
    }

    private static CustomsDeclarationEntity CreateCustomsDeclarationFromDocument(
        string mrn,
        string documentCode,
        string documentReference
    )
    {
        var entity = new CustomsDeclarationEntity
        {
            Id = mrn,
            ClearanceRequest = new ClearanceRequest
            {
                DeclarationUcr = $"ducr-{mrn}",
                Commodities =
                [
                    new Commodity
                    {
                        Documents =
                        [
                            new ImportDocument
                            {
                                DocumentCode = documentCode,
                                DocumentReference = new ImportDocumentReference(documentReference),
                            },
                        ],
                    },
                ],
            },
            Created = new DateTime(2026, 12, 7, 14, 54, 0, DateTimeKind.Utc),
            Updated = new DateTime(2026, 12, 7, 14, 54, 0, DateTimeKind.Utc),
            ETag = "etag",
        };

        entity.OnSave();

        return entity;
    }

    private const string IuuReference1 = "IUU.FR.2026.0000001";
    private const string IuuReference2 = "IUU.FR.2026.0000002";
    private const string IuuReference3 = "IUU.FR.2026.0000003";

    private static void InsertIuuTestData(MemoryDbContext memoryDbContext)
    {
        memoryDbContext.ImportPreNotifications.AddTestData(CreateImportPreNotification("CHEDA.GB.2025.1234567"));

        // mrn1 and mrn2 are related via the same CHED, mrn3 is unrelated
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn1", ["1234567"], [IuuReference1]));
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn2", ["1234567"], [IuuReference2]));
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn3", [], [IuuReference3]));

        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn1", "mrn3"]));

        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference1));
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference2));
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification(IuuReference3));
        memoryDbContext.IuuNotifications.AddTestData(CreateIuuNotification("IUU.FR.2026.9999999"));
    }

    private static IuuNotificationEntity CreateIuuNotification(string iuuReference)
    {
        return new IuuNotificationEntity
        {
            Id = iuuReference,
            IuuNotification = new IuuNotification
            {
                Reference = iuuReference,
                LastUpdated = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
                IuuOption = "IUUOK",
            },
            Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
            Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
            ETag = "etag",
        };
    }

    private static void InsertTestData(MemoryDbContext memoryDbContext)
    {
        memoryDbContext.ImportPreNotifications.AddTestData(CreateImportPreNotification("CHEDA.GB.2025.1234567"));
        memoryDbContext.ImportPreNotifications.AddTestData(CreateImportPreNotification("CHEDA.GB.2025.1234568"));
        memoryDbContext.ImportPreNotifications.AddTestData(CreateImportPreNotification("CHEDA.GB.2025.1234569"));
        memoryDbContext.ImportPreNotifications.AddTestData(CreateImportPreNotification("CHEDA.GB.2025.1234510"));

        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn1", ["1234569", "1234510"]));
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn2", ["1234568", "1234569"]));
        memoryDbContext.CustomsDeclarations.AddTestData(CreateCustomsDeclaration("mrn3", ["1234567", "1234568"]));

        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr1", ["mrn1", "mrn2"]));
        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr2", ["mrn2", "mrn3"]));
        memoryDbContext.Gmrs.AddTestData(CreateGmr("gmr3", ["mrn1"]));

        memoryDbContext.TracesCheds.AddTestData(CreateTracesChed("CHEDP.GB.2025.1234567"));
    }

    private static ImportPreNotificationEntity CreateImportPreNotification(string chedId)
    {
        return new ImportPreNotificationEntity
        {
            Id = chedId,
            CustomsDeclarationIdentifier = chedId.Split('.')[3],
            ImportPreNotification = new ImportPreNotification(),
            Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
            Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
            ETag = "etag",
        };
    }

    private static TracesChedEntity CreateTracesChed(string chedId)
    {
        return new TracesChedEntity
        {
            Id = chedId,
            Ched = new DefraUNVTDCHEDProfile()
            {
                ExchangedDocument = new ExchangedDocument() { Identifier = chedId },
                SpecifiedConsignment = new Consignment(),
            },
            Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
            Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
            ETag = "etag",
        };
    }

    private static CustomsDeclarationEntity CreateCustomsDeclaration(
        string mrn,
        List<string> links,
        List<string>? iuuLinks = null
    )
    {
        iuuLinks ??= [];

        var documents = links
            .Select(x => new ImportDocument
            {
                DocumentReference = new ImportDocumentReference(x),
                DocumentCode = "C640",
            })
            .Concat(
                iuuLinks.Select(x => new ImportDocument
                {
                    DocumentReference = new ImportDocumentReference(x),
                    DocumentCode = "C673",
                })
            )
            .ToArray();

        return new CustomsDeclarationEntity
        {
            Id = mrn,
            ImportPreNotificationIdentifiers = links,
            ClearanceRequest = new ClearanceRequest
            {
                DeclarationUcr = mrn.Replace("mrn", "ducr"),
                Commodities = [new Commodity { Documents = documents }],
            },
            Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
            Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
            ETag = "etag",
        };
    }

    private static GmrEntity CreateGmr(string gmrId, List<string> mrns)
    {
        return new GmrEntity
        {
            Id = gmrId,
            Gmr = new Gmr()
            {
                Declarations = new Declarations() { Customs = mrns.Select(x => new Customs() { Id = x }).ToArray() },
                VehicleRegistrationNumber = "TEST 123",
                TrailerRegistrationNums = ["321 TEST"],
            },
            Created = new DateTime(2025, 4, 3, 10, 0, 0, DateTimeKind.Utc),
            Updated = new DateTime(2025, 4, 3, 10, 15, 0, DateTimeKind.Utc),
            ETag = "etag",
        };
    }

    private static RelatedImportDeclarationsService CreateSubject(MemoryDbContext memoryDbContext)
    {
        return new RelatedImportDeclarationsService(
            new CustomsDeclarationRepository(memoryDbContext),
            new ImportPreNotificationRepository(memoryDbContext),
            new GmrRepository(memoryDbContext),
            new TracesChedRepository(memoryDbContext),
            new ChedReservationRepository(memoryDbContext),
            new IuuNotificationRepository(memoryDbContext)
        );
    }
}
