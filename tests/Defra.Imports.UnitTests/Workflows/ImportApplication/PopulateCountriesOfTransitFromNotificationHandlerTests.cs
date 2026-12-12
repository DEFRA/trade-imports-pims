namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.CountriesOfTransit;
    using Defra.Imports.Workflows.ImportApplication;
    using Moq;
    using Xunit;

    // The activity tests cover the arguments and the requests sent. These cover the constructor checks.
    public sealed class PopulateCountriesOfTransitFromNotificationHandlerTests
    {
        [Fact]
        public void Handler_NullActivity_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateCountriesOfTransitFromNotificationHandler(
                null,
                UninitialisedContext(),
                Mock.Of<IImportRecordCountriesOfTransitPopulator>()));
        }

        [Fact]
        public void Handler_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateCountriesOfTransitFromNotificationHandler(
                new PopulateCountriesOfTransitFromNotification(),
                null,
                Mock.Of<IImportRecordCountriesOfTransitPopulator>()));
        }

        [Fact]
        public void Handler_NullPopulator_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PopulateCountriesOfTransitFromNotificationHandler(
                new PopulateCountriesOfTransitFromNotification(),
                UninitialisedContext(),
                null));
        }

        private static CodeActivityContext UninitialisedContext()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }
    }
}
