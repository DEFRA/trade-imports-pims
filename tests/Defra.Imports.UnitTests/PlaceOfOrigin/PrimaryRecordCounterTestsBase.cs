namespace Defra.Imports.UnitTests.PlaceOfOrigin
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Xunit;

    // The two plug-ins that count the import applications of a place of origin by their primary record (an importer
    // notification or an ITAHC) differ only in the record and in the TRACES setting that switches them on, so one set of
    // cases characterises both through their own entry points. The cases run before and after the migration.
    public abstract class PrimaryRecordCounterTestsBase<TPlugin> : PluginTestBase<TPlugin>
        where TPlugin : class, IPlugin, new()
    {
        private static readonly string[] UpdatedAttributes = { "defraimp_numberofapplications", "defraimp_placeoforiginid" };

        private readonly Guid applicationId = Guid.NewGuid();

        protected PrimaryRecordCounterTestsBase()
        {
            this.Dataverse = new PlaceOfOriginDataverse();
            this.Runtime.Factory
                .Setup(factory => factory.CreateOrganizationService(this.Runtime.UserId))
                .Returns(this.Dataverse.Service.Object);
            this.Runtime.Factory
                .Setup(factory => factory.CreateOrganizationService(Guid.Empty))
                .Returns(this.Dataverse.Service.Object);
        }

        // Whether the plug-in counts when the TRACES setting is on (the ITAHC plug-in) or off (the importer notification plug-in).
        protected abstract bool CountsWhenTracesAreEnabled { get; }

        internal PlaceOfOriginDataverse Dataverse { get; }

        // Sets or clears the primary record that the plug-in counts on an import application image.
        protected abstract void SetPrimaryRecord(defraimp_importapplication application, bool present);

        [Fact]
        public void Execute_RecordRemovedFromAnApplicationWithAPlace_DecrementsThatPlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, true), this.Application(place.Id, false));

            this.Execute();

            this.AssertCounterChange(place, 4);
        }

        [Fact]
        public void Execute_RecordAddedToAnApplicationWithAPlace_IncrementsThatPlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            this.Execute();

            this.AssertCounterChange(place, 6);
        }

        [Fact]
        public void Execute_PlaceChangedWithARecordBefore_DecrementsTheOldPlaceThenIncrementsTheNewPlace()
        {
            var oldPlace = this.SeedPlace(5);
            var newPlace = this.SeedPlace(2);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(oldPlace.Id, true), this.Application(newPlace.Id, true));

            this.Execute();

            Assert.Equal(2, this.Dataverse.Updates.Count);
            Assert.Equal(oldPlace.Id, this.Dataverse.Updates[0].Id);
            Assert.Equal(4, this.Dataverse.Updates[0].ToEntity<defraimp_placeoforigin>().defraimp_NumberofApplications);
            Assert.Equal(newPlace.Id, this.Dataverse.Updates[1].Id);
            Assert.Equal(3, this.Dataverse.Updates[1].ToEntity<defraimp_placeoforigin>().defraimp_NumberofApplications);
            Assert.Equal(4, this.Dataverse.Stored(oldPlace.Id).defraimp_NumberofApplications);
            Assert.Equal(3, this.Dataverse.Stored(newPlace.Id).defraimp_NumberofApplications);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Execute_SamePlaceAndNoChangeOfRecord_WritesNothing(bool hasRecord)
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, hasRecord), this.Application(place.Id, hasRecord));

            this.Execute();

            Assert.Empty(this.Dataverse.Updates);
        }

        [Fact]
        public void Execute_PlaceChangedWithNoRecordBeforeOrAfter_WritesNothing()
        {
            var oldPlace = this.SeedPlace(5);
            var newPlace = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(oldPlace.Id, false), this.Application(newPlace.Id, false));

            this.Execute();

            Assert.Empty(this.Dataverse.Updates);
        }

        [Fact]
        public void Execute_PlaceAddedToAnApplicationWithARecord_IncrementsTheNewPlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(null, true), this.Application(place.Id, true));

            this.Execute();

            this.AssertCounterChange(place, 6);
        }

        [Fact]
        public void Execute_PlaceAddedToAnApplicationWithNoRecord_WritesNothing()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(null, false), this.Application(place.Id, false));

            this.Execute();

            Assert.Empty(this.Dataverse.Updates);
        }

        [Fact]
        public void Execute_PlaceRemovedFromAnApplicationThatHadARecord_DecrementsTheOldPlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, true), this.Application(null, true));

            this.Execute();

            this.AssertCounterChange(place, 4);
        }

        [Fact]
        public void Execute_PlaceRemovedFromAnApplicationThatHadNoRecord_WritesNothing()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(null, false));

            this.Execute();

            Assert.Empty(this.Dataverse.Updates);
        }

        [Fact]
        public void Execute_NeitherImageHasAPlace_ReadsOnlyTheSettingAndWritesNothing()
        {
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(null, true), this.Application(null, false));

            this.Execute();

            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable }, this.Dataverse.Events);
        }

        [Fact]
        public void Execute_CreateWithAPlaceAndARecord_IncrementsThePlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForCreate(this.Application(place.Id, true));

            this.Execute();

            this.AssertCounterChange(place, 6);
        }

        [Fact]
        public void Execute_CreateWithAPlaceAndNoRecord_WritesNothing()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForCreate(this.Application(place.Id, false));

            this.Execute();

            Assert.Empty(this.Dataverse.Updates);
        }

        [Fact]
        public void Execute_DeleteOfAnApplicationWithAPlaceAndARecord_DecrementsThePlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForDelete(this.Application(place.Id, true));

            this.Execute();

            this.AssertCounterChange(place, 4);
        }

        [Fact]
        public void Execute_DeleteOfAnApplicationWithAPlaceAndNoRecord_WritesNothing()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForDelete(this.Application(place.Id, false));

            this.Execute();

            Assert.Empty(this.Dataverse.Updates);
        }

        [Fact]
        public void Execute_UpdateWithAChange_ReadsTheSettingThenEachPlaceThenTheCounterAndWritesAfterEachRead()
        {
            var oldPlace = this.SeedPlace(5);
            var newPlace = this.SeedPlace(2);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(oldPlace.Id, true), this.Application(newPlace.Id, true));

            this.Execute();

            // Each change reads its place again for the counter, and writes only that counter.
            var settingRead = "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable;
            var placeRead = "Query:" + PlaceOfOriginTestData.PlaceOfOriginTable;
            var placeWrite = "Update:" + PlaceOfOriginTestData.PlaceOfOriginTable;
            Assert.Equal(new[] { settingRead, placeRead, placeRead, placeRead, placeWrite, placeRead, placeWrite }, this.Dataverse.Events);
        }

        [Fact]
        public void Execute_CounterChange_UpdatesOnlyTheCounterOfThePlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            this.Execute();

            var update = Assert.Single(this.Dataverse.Updates);
            Assert.Equal(defraimp_placeoforigin.EntityLogicalName, update.LogicalName);
            Assert.Equal(UpdatedAttributes, update.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void Execute_PlaceWithNoCounterYet_IncrementsFromZero()
        {
            var place = this.SeedPlace(null);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            this.Execute();

            this.AssertCounterChange(place, 1);
        }

        [Fact]
        public void Execute_PostImagePlaceThatCannotBeFound_IsTreatedAsNoPlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, true), this.Application(Guid.NewGuid(), true));

            this.Execute();

            // The old place is decremented, as it would be if the place had been removed.
            this.AssertCounterChange(place, 4);
        }

        [Fact]
        public void Execute_PreImagePlaceThatCannotBeFound_IsTreatedAsNoPlace()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(Guid.NewGuid(), true), this.Application(place.Id, true));

            this.Execute();

            this.AssertCounterChange(place, 6);
        }

        [Fact]
        public void Execute_ImagesAsLateBoundEntities_AreCountedAsEarlyBoundOnes()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.LateBound(this.Application(place.Id, false)), this.LateBound(this.Application(place.Id, true)));

            this.Execute();

            this.AssertCounterChange(place, 6);
        }

        [Fact]
        public void Execute_WhenTheSettingSwitchesTheCounterOff_ReadsOnlyTheSettingAndWritesNothing()
        {
            var place = this.SeedPlace(5);
            this.Dataverse.WithTraces(this.CountsWhenTracesAreEnabled ? "false" : "true");
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            this.Execute();

            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable }, this.Dataverse.Events);
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        [InlineData("Delete")]
        public void Execute_AtADepthAboveOne_ReadsAndWritesNothing(string message)
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            var application = this.Application(place.Id, true);
            switch (message)
            {
                case "Create":
                    this.Runtime.ForCreate(application, depth: 2);
                    break;
                case "Update":
                    this.Runtime.ForUpdate(this.Application(place.Id, false), application, depth: 2);
                    break;
                default:
                    this.Runtime.ForDelete(application, depth: 2);
                    break;
            }

            this.Execute();

            Assert.Empty(this.Dataverse.Events);
        }

        // Suspected defect: a counter can go below zero, because a decrement of a place with no counter gives -1.
        [Fact]
        public void Execute_DecrementOfAPlaceWithNoCounter_GivesMinusOne()
        {
            var place = this.SeedPlace(null);
            this.WhenCounting();
            this.Runtime.ForUpdate(this.Application(place.Id, true), this.Application(place.Id, false));

            this.Execute();

            this.AssertCounterChange(place, -1);
        }

        // Suspected defect: a missing setting fails the parse. The failure is neither a business error nor traced.
        [Fact]
        public void Execute_WithNoSetting_FailsAfterReadingOnlyTheSetting()
        {
            var place = this.SeedPlace(5);
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            var exception = Assert.ThrowsAny<Exception>(() => this.Execute());

            Assert.Contains(exception.Flatten(), inner => inner is ArgumentNullException);
            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable }, this.Dataverse.Events);
        }

        // Suspected defect: a setting that is not a Boolean fails the parse.
        [Fact]
        public void Execute_WithASettingThatIsNotABoolean_FailsAfterReadingOnlyTheSetting()
        {
            var place = this.SeedPlace(5);
            this.Dataverse.WithTraces("yes");
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            var exception = Assert.ThrowsAny<Exception>(() => this.Execute());

            Assert.Contains(exception.Flatten(), inner => inner is FormatException);
            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.ConfigurationParameterTable }, this.Dataverse.Events);
        }

        [Fact]
        public void Execute_WhenReadingAPlaceFails_ReachesTheCallerWithoutWriting()
        {
            var place = this.SeedPlace(5);
            this.WhenCounting();
            this.Dataverse.FailReadsOf(PlaceOfOriginTestData.PlaceOfOriginTable, new SimulatedFailureException("read failed"));
            this.Runtime.ForUpdate(this.Application(place.Id, false), this.Application(place.Id, true));

            var exception = Assert.ThrowsAny<Exception>(() => this.Execute());

            Assert.Contains(exception.Flatten(), inner => inner is SimulatedFailureException);
            Assert.Empty(this.Dataverse.Updates);
        }

        private defraimp_placeoforigin SeedPlace(int? healthCertificateCounter)
        {
            var place = PlaceOfOriginTestData.Place(healthCertificateCounter);
            this.Dataverse.Seed(place);
            return place;
        }

        private void WhenCounting()
        {
            this.Dataverse.WithTraces(this.CountsWhenTracesAreEnabled ? "true" : "false");
        }

        private defraimp_importapplication Application(Guid? placeId, bool hasPrimaryRecord)
        {
            var application = new defraimp_importapplication { Id = this.applicationId };
            if (placeId.HasValue)
            {
                application.defraimp_PlaceofOriginid = PlaceOfOriginTestData.PlaceReference(placeId.Value);
            }

            this.SetPrimaryRecord(application, hasPrimaryRecord);
            return application;
        }

        // A late-bound image, as a host that does not use the proxy types supplies one.
        private Entity LateBound(defraimp_importapplication application)
        {
            var entity = new Entity(defraimp_importapplication.EntityLogicalName) { Id = application.Id };
            foreach (var attribute in application.Attributes.Where(attribute => attribute.Key != defraimp_importapplication.EntityLogicalName + "id"))
            {
                entity[attribute.Key] = attribute.Value;
            }

            return entity;
        }

        private void AssertCounterChange(defraimp_placeoforigin place, int expected)
        {
            var update = Assert.Single(this.Dataverse.Updates);
            Assert.Equal(place.Id, update.Id);
            Assert.Equal(expected, update.ToEntity<defraimp_placeoforigin>().defraimp_NumberofApplications);
            Assert.Equal(expected, this.Dataverse.Stored(place.Id).defraimp_NumberofApplications);
        }
    }
}
