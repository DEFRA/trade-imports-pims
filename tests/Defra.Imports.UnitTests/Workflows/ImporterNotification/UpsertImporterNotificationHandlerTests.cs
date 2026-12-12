namespace Defra.Imports.UnitTests.Workflows.ImporterNotification
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.ImporterNotifications;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Workflows.ImporterNotification;
    using Moq;
    using Xunit;

    public sealed class UpsertImporterNotificationHandlerTests
    {
        [Fact]
        public void Handler_NullActivity_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new UpsertImporterNotificationHandler(
                null,
                UninitialisedContext(),
                Mock.Of<IImporterNotificationUpserter>(),
                Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Handler_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new UpsertImporterNotificationHandler(
                new UpsertImporterNotification(),
                null,
                Mock.Of<IImporterNotificationUpserter>(),
                Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Handler_NullUpserter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new UpsertImporterNotificationHandler(
                new UpsertImporterNotification(),
                UninitialisedContext(),
                null,
                Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Handler_NullLogWriter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new UpsertImporterNotificationHandler(
                new UpsertImporterNotification(),
                UninitialisedContext(),
                Mock.Of<IImporterNotificationUpserter>(),
                null));
        }

        private static CodeActivityContext UninitialisedContext()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }
    }
}
