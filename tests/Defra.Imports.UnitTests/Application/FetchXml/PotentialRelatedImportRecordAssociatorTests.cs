namespace Defra.Imports.UnitTests.Application.FetchXml
{
    using System;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Infrastructure.Logging;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The cases of this service are written through PotentialRelatedImportRecordSearch and stay there, because only
    // that activity uses it. These cases are the ones that the activity cannot reach: its constructor contract, and
    // a missing reference, which the handler checks first.
    public sealed class PotentialRelatedImportRecordAssociatorTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly Mock<IFetchXmlTemplateFetcher> fetcher = new Mock<IFetchXmlTemplateFetcher>(MockBehavior.Strict);
        private readonly PotentialRelatedImportRecordAssociator associator;

        public PotentialRelatedImportRecordAssociatorTests()
        {
            this.associator = new PotentialRelatedImportRecordAssociator(this.fetcher.Object, this.service.Object, Mock.Of<ILogWriter>());
        }

        [Fact]
        public void Constructor_NullFetcher_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordAssociator(null, this.service.Object, Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordAssociator(this.fetcher.Object, null, Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Constructor_NullLogWriter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordAssociator(this.fetcher.Object, this.service.Object, null));
        }

        [Fact]
        public void Associate_NoItahc_FailsAndCallsNothing()
        {
            var exception = Assert.Throws<ArgumentNullException>(() => this.associator.Associate(this.Primary(), null, this.Notification()));

            Assert.Equal("itahc", exception.ParamName);
            this.service.VerifyNoOtherCalls();
            this.fetcher.VerifyNoOtherCalls();
        }

        [Fact]
        public void Associate_NoImporterNotification_FailsAndCallsNothing()
        {
            var exception = Assert.Throws<ArgumentNullException>(() => this.associator.Associate(this.Primary(), new EntityReference("defraimp_itahc", Guid.NewGuid()), null));

            Assert.Equal("importerNotification", exception.ParamName);
            this.service.VerifyNoOtherCalls();
            this.fetcher.VerifyNoOtherCalls();
        }

        private EntityReference Primary()
        {
            return new EntityReference("defraimp_matchrecord", Guid.NewGuid());
        }

        private EntityReference Notification()
        {
            return new EntityReference("defraimp_importernotification", Guid.NewGuid());
        }
    }
}
