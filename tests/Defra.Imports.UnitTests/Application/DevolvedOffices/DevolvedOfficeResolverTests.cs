namespace Defra.Imports.UnitTests.Application.DevolvedOffices
{
    using System;
    using Defra.Imports.Application.DevolvedOffices;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class DevolvedOfficeResolverTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;

        public DevolvedOfficeResolverTests()
        {
            this.context = new ImportsContext(this.service.Object);
        }

        [Fact]
        public void Constructor_NullPostcodeRegions_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DevolvedOfficeResolver(null, new ConfigurationParameterQueries(this.context)));
        }

        [Fact]
        public void Constructor_NullConfigurationParameters_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new DevolvedOfficeResolver(new PostcodeRegionQueries(this.context), null));
        }
    }
}
