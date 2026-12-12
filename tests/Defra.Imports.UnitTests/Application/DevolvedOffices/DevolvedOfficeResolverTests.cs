namespace Defra.Imports.UnitTests.Application.DevolvedOffices
{
    using System;
    using Defra.Imports.Application.DevolvedOffices;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Plugins.DevolvedOffices;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    // The full set of cases for the logic that the ITAHC and importer notification plug-ins share. They were written
    // through the ITAHC plug-in and run against the legacy code before the migration, and were moved here once the
    // migrated plug-in passed them. The names are kept, with Resolve for Execute because the service is called directly.
    public sealed class DevolvedOfficeResolverTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly Guid unknownOfficeId = Guid.NewGuid();
        private readonly Guid matchedOfficeId = Guid.NewGuid();
        private readonly DevolvedOfficeResolver resolver;

        public DevolvedOfficeResolverTests()
        {
            var context = new ImportsContext(this.service.Object);
            this.resolver = new DevolvedOfficeResolver(new PostcodeRegionQueries(context), new ConfigurationParameterQueries(context));
        }

        [Fact]
        public void Constructor_NullPostcodeRegions_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DevolvedOfficeResolver(null, new ConfigurationParameterQueries(new ImportsContext(this.service.Object))));
        }

        [Fact]
        public void Constructor_NullConfigurationParameters_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DevolvedOfficeResolver(new PostcodeRegionQueries(new ImportsContext(this.service.Object)), null));
        }

        [Fact]
        public void Resolve_WithAPostcodeOfFourCharacters_ReadsOncePerPrefixLongestFirstUntilOneMatches()
        {
            var prefixes = this.service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("n", this.matchedOfficeId));

            var office = this.resolver.Resolve("N4 3AG");

            Assert.Equal(new[] { "n43a", "n43", "n4", "n" }, prefixes);
            Assert.Equal(this.matchedOfficeId, office.Id);
        }

        [Fact]
        public void Resolve_WithAMatchingLongerPrefix_StopsReadingAtTheFirstMatch()
        {
            var prefixes = this.service.ReturnsPostcodeRegions(
                DevolvedOfficeServiceExtensions.Region("g", Guid.NewGuid()),
                DevolvedOfficeServiceExtensions.Region("gu", this.matchedOfficeId));

            var office = this.resolver.Resolve("GU1 1AF");

            Assert.Equal(new[] { "gu11", "gu1", "gu" }, prefixes);
            Assert.Equal(this.matchedOfficeId, office.Id);
        }

        [Fact]
        public void Resolve_WithAPostcodeWhoseRegionIsOneCharacter_ReturnsTheDevolvedOfficeOfThatRegion()
        {
            this.service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            var office = this.resolver.Resolve("G1 1BX");

            Assert.Equal(this.matchedOfficeId, office.Id);
        }

        [Fact]
        public void Resolve_WithAPostcodeAsLongAsTheLongestPrefix_ReadsItOnceAndReturnsTheDevolvedOffice()
        {
            var prefixes = this.service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("sy25", this.matchedOfficeId));

            var office = this.resolver.Resolve("SY25");

            Assert.Equal(new[] { "sy25" }, prefixes);
            Assert.Equal(this.matchedOfficeId, office.Id);
        }

        [Fact]
        public void Resolve_WithAPostcodeShorterThanTheLongestPrefix_ReadsOnlyThePrefixesItCanFormAndUsesTheUnknownOffice()
        {
            var prefixes = this.service.ReturnsPostcodeRegions();
            this.service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            var office = this.resolver.Resolve("N");

            Assert.Equal(new[] { "n" }, prefixes);
            Assert.Equal(this.unknownOfficeId, office.Id);
        }

        [Fact]
        public void Resolve_WithSpacesAndCapitals_MatchesTheLowerCasePrefixWithSpacesRemoved()
        {
            var prefixes = this.service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("sy22", this.matchedOfficeId));

            var office = this.resolver.Resolve("SY 22 5AA");

            Assert.Equal(new[] { "sy22" }, prefixes);
            Assert.Equal(this.matchedOfficeId, office.Id);
        }

        [Fact]
        public void Resolve_WithAnUnknownPostcode_ReturnsTheUnknownDevolvedOfficeAsATeamReference()
        {
            this.service.ReturnsPostcodeRegions();
            this.service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            var office = this.resolver.Resolve("FAKEPOSTCODE");

            Assert.Equal(this.unknownOfficeId, office.Id);
            Assert.Equal(DevolvedOfficeServiceExtensions.TeamLogicalName, office.LogicalName);
        }

        [Fact]
        public void Resolve_WithAnUnknownPostcode_ReadsTheUnknownOfficeByItsConfigurationKeyOnce()
        {
            this.service.ReturnsPostcodeRegions();
            var queries = this.service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.resolver.Resolve("FAKEPOSTCODE");

            var condition = Assert.Single(Assert.Single(queries).GetAllConditions());
            Assert.Equal(defraexp_configurationparameter.Fields.defraexp_Key, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("defraimp_unknown_devolved_office_id", Assert.Single(condition.Values));
        }

        [Fact]
        public void Resolve_WithAMatch_ReadsPostcodeRegionsOnlyAndWritesNothing()
        {
            this.service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            this.resolver.Resolve("G1 1BX");

            this.service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Exactly(4));
            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Resolve_WithNoMatch_ReadsTheUnknownOfficeAfterThePostcodeRegionsAndWritesNothing()
        {
            this.service.ReturnsPostcodeRegions();
            this.service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.resolver.Resolve("FAKEPOSTCODE");

            this.service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Exactly(4));
            this.service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Resolve_WithANullPostcode_ReadsNoPostcodeRegionAndReturnsTheUnknownOffice()
        {
            this.service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            var office = this.resolver.Resolve(null);

            Assert.Equal(this.unknownOfficeId, office.Id);
            this.service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.service.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Resolve_WithAPostcodeThatIsEmptyOnceSpacesAreRemoved_ReadsNoPostcodeRegionAndReturnsTheUnknownOffice(string postcode)
        {
            this.service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            var office = this.resolver.Resolve(postcode);

            Assert.Equal(this.unknownOfficeId, office.Id);
            this.service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.service.VerifyNoOtherCalls();
        }
    }
}
