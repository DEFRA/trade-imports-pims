namespace Defra.Imports.UnitTests.Application.ImpTypes
{
    using System;
    using Defra.Imports.Application.ImpTypes;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The entry point tests cover the use case. These cover the branches that are awkward to reach through it.
    public sealed class ImpTypeResolverTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImpTypeResolver resolver;

        public ImpTypeResolverTests()
        {
            this.resolver = new ImpTypeResolver(new ImpTypeQueries(new ImportsContext(this.service.Object)));
        }

        [Fact]
        public void Constructor_NullQueries_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImpTypeResolver(null));
        }

        [Fact]
        public void Resolve_NullCode_ReturnsNullWithoutReading()
        {
            Assert.Null(this.resolver.Resolve(null));
            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Resolve_MatchingCode_ReturnsAReferenceToTheImpTypeWithoutAName()
        {
            var id = Guid.NewGuid();
            this.service.ReturnsRecords(defraimp_imptype.EntityLogicalName, new defraimp_imptype { Id = id });

            var reference = this.resolver.Resolve("CVEDA");

            Assert.Equal(defraimp_imptype.EntityLogicalName, reference.LogicalName);
            Assert.Equal(id, reference.Id);
            Assert.Null(reference.Name);
        }

        [Fact]
        public void Resolve_UnknownCode_ReturnsNull()
        {
            this.service.ReturnsRecords(defraimp_imptype.EntityLogicalName);

            Assert.Null(this.resolver.Resolve("CVEDA"));
        }
    }
}
