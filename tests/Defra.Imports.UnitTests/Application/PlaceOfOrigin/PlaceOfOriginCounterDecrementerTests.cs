namespace Defra.Imports.UnitTests.Application.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Xunit;

    // The cases are run through the activity's entry point. These are the constructor checks.
    public sealed class PlaceOfOriginCounterDecrementerTests
    {
        private readonly PlaceOfOriginDataverse dataverse = new PlaceOfOriginDataverse();

        [Fact]
        public void Constructor_NullCounters_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PlaceOfOriginCounterDecrementer(null, this.dataverse.Service.Object));
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            var counters = new PlaceOfOriginCounters(new PlaceOfOriginQueries(new ImportsContext(this.dataverse.Service.Object)), this.dataverse.Service.Object);

            Assert.Throws<ArgumentNullException>(() => new PlaceOfOriginCounterDecrementer(counters, null));
        }

        [Fact]
        public void Instance_ImplementsThePlaceOfOriginCounterDecrementerInterface()
        {
            var counters = new PlaceOfOriginCounters(new PlaceOfOriginQueries(new ImportsContext(this.dataverse.Service.Object)), this.dataverse.Service.Object);

            Assert.IsAssignableFrom<IPlaceOfOriginCounterDecrementer>(new PlaceOfOriginCounterDecrementer(counters, this.dataverse.Service.Object));
        }
    }
}
