namespace Defra.Imports.UnitTests.Application.Replacements
{
    using System;
    using Defra.Imports.Application.Replacements;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The entry point tests cover the use case. These cover the branches that are awkward to reach through it.
    public sealed class ReplacementLinkerTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ReplacementLinker linker;

        public ReplacementLinkerTests()
        {
            this.linker = new ReplacementLinker(new ReplacementQueries(new ImportsContext(this.service.Object)), this.service.Object);
        }

        [Fact]
        public void Constructor_NullQueries_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ReplacementLinker(null, this.service.Object));
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ReplacementLinker(new ReplacementQueries(new ImportsContext(this.service.Object)), null));
        }

        [Fact]
        public void LinkReplaced_NullRecord_ThrowsWithoutCallingTheService()
        {
            Assert.Throws<ArgumentNullException>(() => this.linker.LinkReplaced(null, "OLD-1"));
            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void LinkReplacing_NullRecord_ThrowsWithoutCallingTheService()
        {
            Assert.Throws<ArgumentNullException>(() => this.linker.LinkReplacing(null, "NEW-1"));
            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void LinkReplaced_NoMatch_ReturnsNullAndWritesNothing()
        {
            this.service.ReturnsRecords(defraimp_itahc.EntityLogicalName);

            var result = this.linker.LinkReplaced(new EntityReference(defraimp_itahc.EntityLogicalName, Guid.NewGuid()), "OLD-1");

            Assert.Null(result);
            this.service.VerifyQueried(defraimp_itahc.EntityLogicalName, Times.Once());
            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void LinkReplacing_UnsupportedTable_ThrowsWithoutCallingTheService()
        {
            Assert.Throws<ArgumentException>(() => this.linker.LinkReplacing(new EntityReference("account", Guid.NewGuid()), "NEW-1"));
            this.service.VerifyNoOtherCalls();
        }
    }
}
