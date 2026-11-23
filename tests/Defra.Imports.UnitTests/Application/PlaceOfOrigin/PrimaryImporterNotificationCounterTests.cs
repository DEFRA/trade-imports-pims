namespace Defra.Imports.UnitTests.Application.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Xunit;

    // The full set of cases is run through the plug-in's entry point. These are the cases that it cannot reach.
    public sealed class PrimaryImporterNotificationCounterTests
    {
        private readonly PlaceOfOriginDataverse dataverse = new PlaceOfOriginDataverse();
        private readonly PrimaryImporterNotificationCounter counter;

        public PrimaryImporterNotificationCounterTests()
        {
            this.counter = new PrimaryImporterNotificationCounter(
                new ConfigurationParameterQueries(new ImportsContext(this.dataverse.Service.Object)),
                new PlaceOfOriginCounters(new PlaceOfOriginQueries(new ImportsContext(this.dataverse.Service.Object)), this.dataverse.Service.Object));
        }

        [Fact]
        public void Constructor_NullConfigurationParameters_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PrimaryImporterNotificationCounter(
                null,
                new PlaceOfOriginCounters(new PlaceOfOriginQueries(new ImportsContext(this.dataverse.Service.Object)), this.dataverse.Service.Object)));
        }

        [Fact]
        public void Constructor_NullCounters_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PrimaryImporterNotificationCounter(new ConfigurationParameterQueries(new ImportsContext(this.dataverse.Service.Object)), null));
        }

        [Fact]
        public void Instance_ImplementsThePrimaryImporterNotificationCounter()
        {
            Assert.IsAssignableFrom<IPrimaryImporterNotificationCounter>(this.counter);
        }

        [Theory]
        [InlineData("true")]
        [InlineData("false")]
        public void Count_WithNoImages_ReadsOnlyTheSettingAndWritesNothing(string setting)
        {
            this.dataverse.WithTraces(setting);

            this.counter.Count(null, null);

            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable }, this.dataverse.Events);
        }

        [Theory]
        [InlineData("true")]
        [InlineData("false")]
        public void Count_WithImagesThatHaveNoPlace_ReadsOnlyTheSettingAndWritesNothing(string setting)
        {
            this.dataverse.WithTraces(setting);
            var image = new PlaceOfOriginCountingContext(null, true, true, null, null);

            this.counter.Count(image, image);

            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable }, this.dataverse.Events);
        }
    }
}
