namespace Defra.Imports.UnitTests.Application.CountriesOfTransit
{
    using System;
    using System.Linq;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The entry point tests cover the use case. These cover the branches that are awkward to reach through it.
    public sealed class CountriesOfTransitReplacerTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly CountriesOfTransitReplacer replacer;

        public CountriesOfTransitReplacerTests()
        {
            this.replacer = new CountriesOfTransitReplacer(new CountryOfTransitQueries(this.service.Object), this.service.Object);
        }

        [Fact]
        public void Constructor_NullQueries_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountriesOfTransitReplacer(null, this.service.Object));
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountriesOfTransitReplacer(new CountryOfTransitQueries(this.service.Object), null));
        }

        [Fact]
        public void Replace_NullStates_ReadsAndWritesNothing()
        {
            this.replacer.Replace(Guid.NewGuid(), null);

            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Replace_SeveralStates_SplitsThemOnCommasAndMatchesEach()
        {
            this.service.ReturnsRecords(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName);
            var queries = this.service.ReturnsRecords(defra_country.EntityLogicalName);
            this.service.RecordsAssociations();
            this.service.Setup(value => value.Disassociate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()));

            this.replacer.Replace(Guid.NewGuid(), "GB, FRA,Spain");

            Assert.Equal(
                new[] { "GB", "FRA", "Spain" },
                Assert.Single(queries).GetAllConditions().Select(condition => (string)Assert.Single(condition.Values)));
        }
    }
}
