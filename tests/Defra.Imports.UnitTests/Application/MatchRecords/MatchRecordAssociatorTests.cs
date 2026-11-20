namespace Defra.Imports.UnitTests.Application.MatchRecords
{
    using System;
    using Defra.Imports.Application.MatchRecords;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class MatchRecordAssociatorTests
    {
        private readonly EntityReference importRecord = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference matchRecord = new EntityReference("defraimp_matchrecord", Guid.NewGuid());

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new MatchRecordAssociator(null));
        }

        [Fact]
        public void Associate_NullImportRecord_ThrowsWithoutCallingTheService()
        {
            var service = new Mock<IOrganizationService>(MockBehavior.Strict);

            Assert.Throws<ArgumentNullException>(() => new MatchRecordAssociator(service.Object).Associate(null, this.matchRecord, "relationship"));
            service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Associate_NullMatchRecord_ThrowsWithoutCallingTheService()
        {
            var service = new Mock<IOrganizationService>(MockBehavior.Strict);

            Assert.Throws<ArgumentNullException>(() => new MatchRecordAssociator(service.Object).Associate(this.importRecord, null, "relationship"));
            service.VerifyNoOtherCalls();
        }
    }
}
