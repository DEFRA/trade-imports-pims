namespace Defra.Imports.UnitTests.Application.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Xunit;

    // The full set of cases is run through the plug-in's entry point. These are the cases that it cannot reach.
    public sealed class InspectionsSinceLastCheckCounterTests
    {
        private readonly PlaceOfOriginDataverse dataverse = new PlaceOfOriginDataverse();
        private readonly InspectionsSinceLastCheckCounter counter;

        public InspectionsSinceLastCheckCounterTests()
        {
            this.counter = new InspectionsSinceLastCheckCounter(
                new PlaceOfOriginCounters(new PlaceOfOriginQueries(new ImportsContext(this.dataverse.Service.Object)), this.dataverse.Service.Object));
        }

        [Fact]
        public void Constructor_NullCounters_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new InspectionsSinceLastCheckCounter(null));
        }

        [Fact]
        public void Instance_ImplementsTheInspectionsSinceLastCheckCounter()
        {
            Assert.IsAssignableFrom<IInspectionsSinceLastCheckCounter>(this.counter);
        }

        [Fact]
        public void Count_WithNoImages_ReadsAndWritesNothing()
        {
            this.counter.Count(null, null);

            Assert.Empty(this.dataverse.Events);
        }
    }
}
