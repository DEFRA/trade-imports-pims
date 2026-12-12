namespace Defra.Imports.UnitTests.Workflows.FieldMapping
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.FieldMapping;
    using Defra.Imports.Workflows.ImportApplication;
    using Defra.Imports.Workflows.MatchRecord;
    using Moq;
    using Xunit;

    // The handlers only adapt the arguments of their activities to the application services, and the entry-point tests
    // prove that, so these tests check only the constructors.
    public sealed class FieldMappingHandlerTests
    {
        [Fact]
        public void MapFieldsFromItahcToImportRecordHandler_NullArgument_ThrowsArgumentNullException()
        {
            var activity = new MapFieldsFromItahcToImportRecord();
            var fieldMapper = new Mock<IRecordFieldMapper>(MockBehavior.Strict).Object;

            Assert.Throws<ArgumentNullException>(() => new MapFieldsFromItahcToImportRecordHandler(null, UninitialisedContext(), fieldMapper));
            Assert.Throws<ArgumentNullException>(() => new MapFieldsFromItahcToImportRecordHandler(activity, null, fieldMapper));
            Assert.Throws<ArgumentNullException>(() => new MapFieldsFromItahcToImportRecordHandler(activity, UninitialisedContext(), null));
        }

        [Fact]
        public void MapFieldsFromNotificationToImportRecordHandler_NullArgument_ThrowsArgumentNullException()
        {
            var activity = new MapFieldsFromNotificationToImportRecord();
            var fieldMapper = new Mock<IRecordFieldMapper>(MockBehavior.Strict).Object;

            Assert.Throws<ArgumentNullException>(() => new MapFieldsFromNotificationToImportRecordHandler(null, UninitialisedContext(), fieldMapper));
            Assert.Throws<ArgumentNullException>(() => new MapFieldsFromNotificationToImportRecordHandler(activity, null, fieldMapper));
            Assert.Throws<ArgumentNullException>(() => new MapFieldsFromNotificationToImportRecordHandler(activity, UninitialisedContext(), null));
        }

        [Fact]
        public void PopulateImportRecordFromITAHCHandler_NullArgument_ThrowsArgumentNullException()
        {
            var activity = new PopulateImportRecordFromITAHC();
            var populator = new Mock<IImportRecordPopulator>(MockBehavior.Strict).Object;

            Assert.Throws<ArgumentNullException>(() => new PopulateImportRecordFromITAHCHandler(null, UninitialisedContext(), populator));
            Assert.Throws<ArgumentNullException>(() => new PopulateImportRecordFromITAHCHandler(activity, null, populator));
            Assert.Throws<ArgumentNullException>(() => new PopulateImportRecordFromITAHCHandler(activity, UninitialisedContext(), null));
        }

        [Fact]
        public void PopulateImportRecordFromImporterNotificationHandler_NullArgument_ThrowsArgumentNullException()
        {
            var activity = new PopulateImportRecordFromImporterNotification();
            var populator = new Mock<IImportRecordPopulator>(MockBehavior.Strict).Object;

            Assert.Throws<ArgumentNullException>(() => new PopulateImportRecordFromImporterNotificationHandler(null, UninitialisedContext(), populator));
            Assert.Throws<ArgumentNullException>(() => new PopulateImportRecordFromImporterNotificationHandler(activity, null, populator));
            Assert.Throws<ArgumentNullException>(() => new PopulateImportRecordFromImporterNotificationHandler(activity, UninitialisedContext(), null));
        }

        private static CodeActivityContext UninitialisedContext()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }
    }
}
