namespace Defra.Imports.UnitTests.Workflows.Utils
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Workflows.Utils;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    public sealed class AssociateImportRecordToMatchRecordHandlerTests
    {
        [Fact]
        public void Handler_NullActivity_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new AssociateImportRecordToMatchRecordHandler(
                null,
                UninitialisedContext(),
                new Mock<IOrganizationService>(MockBehavior.Strict).Object));
        }

        [Fact]
        public void Handler_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new AssociateImportRecordToMatchRecordHandler(
                new AssociateImportRecordToMatchRecord(),
                null,
                new Mock<IOrganizationService>(MockBehavior.Strict).Object));
        }

        [Fact]
        public void Handler_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new AssociateImportRecordToMatchRecordHandler(
                new AssociateImportRecordToMatchRecord(),
                UninitialisedContext(),
                null));
        }

        private static CodeActivityContext UninitialisedContext()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }
    }
}
