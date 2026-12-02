namespace Defra.Imports.UnitTests.Application.CountriesOfTransit
{
    using System;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The entry point tests cover the use case. These cover the guards that are awkward to reach through it.
    public sealed class ImportRecordCountriesOfTransitPopulatorTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportRecordCountriesOfTransitPopulator populator;

        public ImportRecordCountriesOfTransitPopulatorTests()
        {
            this.populator = new ImportRecordCountriesOfTransitPopulator(new CountryOfTransitLinkQueries(this.service.Object), this.service.Object);
        }

        [Fact]
        public void Constructor_NullQueries_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImportRecordCountriesOfTransitPopulator(null, this.service.Object));
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImportRecordCountriesOfTransitPopulator(new CountryOfTransitLinkQueries(this.service.Object), null));
        }

        [Fact]
        public void PopulateFromNotification_NullNotification_ThrowsWithoutCallingTheService()
        {
            var importRecord = new EntityReference(defraimp_importapplication.EntityLogicalName, Guid.NewGuid());

            Assert.Throws<ArgumentNullException>(() => this.populator.PopulateFromNotification(null, importRecord));

            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void PopulateFromNotification_NullImportRecord_ThrowsWithoutCallingTheService()
        {
            var notification = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());

            Assert.Throws<ArgumentNullException>(() => this.populator.PopulateFromNotification(notification, null));

            this.service.VerifyNoOtherCalls();
        }
    }
}
