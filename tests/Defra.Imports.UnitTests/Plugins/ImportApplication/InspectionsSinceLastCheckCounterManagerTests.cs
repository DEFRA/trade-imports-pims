namespace Defra.Imports.UnitTests.Plugins.ImportApplication
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Plugins.ImportApplication;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Xunit;

    // Characterises the plug-in through IPlugin.Execute, so that the same cases run before and after its migration.
    // It keeps the count of records since the last inspection of a place of origin when an application moves to completion
    // (or back). It is registered on one step, a synchronous post-operation Update, with both images.
    public sealed class InspectionsSinceLastCheckCounterManagerTests : PluginTestBase<InspectionsSinceLastCheckCounterManager>
    {
        private const string CounterAttribute = "defraimp_numberofapplicationssincelastinspection";
        private const int Satisfactory = (int)defraimp_importapplication_defraimp_inspectionoutcome.Satisfactory;
        private const int Unsatisfactory = (int)defraimp_importapplication_defraimp_inspectionoutcome.Unsatisfactory;
        private const int AwaitingResultOfChecks = (int)defraimp_importapplication_defraimp_inspectionoutcome.AwaitingResultofChecks;
        private const int NotVisited = (int)defraimp_importapplication_defraimp_inspectionoutcome.NotVisited;

        private readonly Guid applicationId = Guid.NewGuid();
        private readonly PlaceOfOriginDataverse dataverse = new PlaceOfOriginDataverse();

        public InspectionsSinceLastCheckCounterManagerTests()
        {
            this.Runtime.Factory
                .Setup(factory => factory.CreateOrganizationService(this.Runtime.UserId))
                .Returns(this.dataverse.Service.Object);
            this.Runtime.Factory
                .Setup(factory => factory.CreateOrganizationService(Guid.Empty))
                .Returns(this.dataverse.Service.Object);
        }

        [Theory]
        [InlineData(Satisfactory)]
        [InlineData(Unsatisfactory)]
        public void Execute_MovedToCompletionAfterAnInspection_SetsTheCountToZero(int outcome)
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, outcome));

            this.Execute();

            this.AssertCount(place, 0);
        }

        [Theory]
        [InlineData(AwaitingResultOfChecks)]
        [InlineData(NotVisited)]
        [InlineData(null)]
        public void Execute_MovedToCompletionWithoutAnInspection_IncrementsTheCount(int? outcome)
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, outcome));

            this.Execute();

            this.AssertCount(place, 8);
        }

        [Theory]
        [InlineData(AwaitingResultOfChecks)]
        [InlineData(null)]
        public void Execute_MovedBackFromCompletionWithoutAnInspection_DecrementsTheCount(int? outcome)
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, true, null), this.Application(place.Id, false, outcome));

            this.Execute();

            this.AssertCount(place, 6);
        }

        [Theory]
        [InlineData(Satisfactory)]
        [InlineData(Unsatisfactory)]
        [InlineData(NotVisited)]
        public void Execute_MovedBackFromCompletionWithAnotherOutcome_WritesNothing(int outcome)
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, true, null), this.Application(place.Id, false, outcome));

            this.Execute();

            Assert.Empty(this.dataverse.Updates);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void Execute_CompletionUnchanged_WritesNothing(bool before, bool after)
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, before, null), this.Application(place.Id, after, Satisfactory));

            this.Execute();

            Assert.Empty(this.dataverse.Updates);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Execute_CompletionNotSetInOneImage_WritesNothing(bool completeInTheImageThatHasIt, bool isTheBeforeImage)
        {
            var place = this.SeedPlace(7);
            var before = this.Application(place.Id, null, null);
            var after = this.Application(place.Id, null, Satisfactory);
            (isTheBeforeImage ? before : after).defraimp_MovetoCompletion = completeInTheImageThatHasIt;
            this.Runtime.ForUpdate(before, after);

            this.Execute();

            Assert.Empty(this.dataverse.Updates);
        }

        [Fact]
        public void Execute_SettingTheCountToZero_ReadsEachPlaceOnceAndDoesNotReadTheCount()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, Satisfactory));

            this.Execute();

            var placeRead = "Query:" + PlaceOfOriginTestData.PlaceOfOriginTable;
            Assert.Equal(new[] { placeRead, placeRead, "Update:" + PlaceOfOriginTestData.PlaceOfOriginTable }, this.dataverse.Events);
        }

        [Fact]
        public void Execute_ChangingTheCount_ReadsEachPlaceThenTheCountAndWritesLast()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, NotVisited));

            this.Execute();

            var placeRead = "Query:" + PlaceOfOriginTestData.PlaceOfOriginTable;
            Assert.Equal(new[] { placeRead, placeRead, placeRead, "Update:" + PlaceOfOriginTestData.PlaceOfOriginTable }, this.dataverse.Events);
        }

        [Fact]
        public void Execute_CountChange_UpdatesOnlyTheCountOfThePlace()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, NotVisited));

            this.Execute();

            var update = Assert.Single(this.dataverse.Updates);
            Assert.Equal(defraimp_placeoforigin.EntityLogicalName, update.LogicalName);
            Assert.Equal(
                new[] { CounterAttribute, "defraimp_placeoforiginid" },
                update.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void Execute_PlaceWithNoCountYet_IncrementsFromZero()
        {
            var place = this.SeedPlace(null);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, NotVisited));

            this.Execute();

            this.AssertCount(place, 1);
        }

        [Fact]
        public void Execute_PlaceChangedAsTheApplicationCompletes_UpdatesThePostImagePlace()
        {
            var oldPlace = this.SeedPlace(7);
            var newPlace = this.SeedPlace(3);
            this.Runtime.ForUpdate(this.Application(oldPlace.Id, false, null), this.Application(newPlace.Id, true, Satisfactory));

            this.Execute();

            this.AssertCount(newPlace, 0);
            Assert.Equal(7, this.dataverse.Stored(oldPlace.Id).defraimp_numberofapplicationssincelastinspection);
        }

        [Fact]
        public void Execute_WithAPlaceInOneImageOnly_ReadsThatPlaceAndWritesNothing()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(null, false, null), this.Application(place.Id, true, Satisfactory));

            this.Execute();

            Assert.Equal(new[] { "Query:" + PlaceOfOriginTestData.PlaceOfOriginTable }, this.dataverse.Events);
        }

        [Fact]
        public void Execute_WithNoPlaceInEitherImage_ReadsAndWritesNothing()
        {
            this.Runtime.ForUpdate(this.Application(null, false, null), this.Application(null, true, Satisfactory));

            this.Execute();

            Assert.Empty(this.dataverse.Events);
        }

        [Fact]
        public void Execute_WithAPlaceThatCannotBeFound_WritesNothing()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(Guid.NewGuid(), false, null), this.Application(place.Id, true, Satisfactory));

            this.Execute();

            Assert.Empty(this.dataverse.Updates);
        }

        [Fact]
        public void Execute_ImagesAsLateBoundEntities_AreHandledAsEarlyBoundOnes()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(
                this.LateBound(this.Application(place.Id, false, null)),
                this.LateBound(this.Application(place.Id, true, NotVisited)));

            this.Execute();

            this.AssertCount(place, 8);
        }

        [Fact]
        public void Execute_AtADepthAboveOne_ReadsAndWritesNothing()
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, Satisfactory), depth: 2);

            this.Execute();

            Assert.Empty(this.dataverse.Events);
        }

        [Theory]
        [InlineData("OtherEntity")]
        [InlineData("PreOperationStage")]
        [InlineData("Asynchronous")]
        [InlineData("Create")]
        [InlineData("Delete")]
        [InlineData("NoTarget")]
        [InlineData("NoPreImage")]
        [InlineData("NoPostImage")]
        public void Execute_WithAStepThatDoesNotMatchTheRegistration_FailsWithoutCallingTheService(string mismatch)
        {
            var place = this.SeedPlace(7);
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, Satisfactory));
            switch (mismatch)
            {
                case "OtherEntity":
                    this.Runtime.ForStep("Update", "account", 40, 0);
                    break;
                case "PreOperationStage":
                    this.Runtime.ForStep("Update", defraimp_importapplication.EntityLogicalName, 20, 0);
                    break;
                case "Asynchronous":
                    this.Runtime.ForStep("Update", defraimp_importapplication.EntityLogicalName, 40, 1);
                    break;
                case "Create":
                case "Delete":
                    this.Runtime.ForStep(mismatch, defraimp_importapplication.EntityLogicalName, 40, 0);
                    break;
                case "NoTarget":
                    this.Runtime.WithoutTarget();
                    break;
                case "NoPreImage":
                    this.Runtime.PreImages.Clear();
                    break;
                default:
                    this.Runtime.PostImages.Clear();
                    break;
            }

            Assert.Throws<InvalidPluginExecutionException>(() => this.Execute());
            Assert.Empty(this.dataverse.Events);
        }

        [Fact]
        public void Execute_WhenReadingAPlaceFails_ReachesTheCallerWithoutWriting()
        {
            var place = this.SeedPlace(7);
            this.dataverse.FailReadsOf(PlaceOfOriginTestData.PlaceOfOriginTable, new SimulatedFailureException("read failed"));
            this.Runtime.ForUpdate(this.Application(place.Id, false, null), this.Application(place.Id, true, Satisfactory));

            var exception = Assert.ThrowsAny<Exception>(() => this.Execute());

            Assert.Contains(exception.Flatten(), inner => inner is SimulatedFailureException);
            Assert.Empty(this.dataverse.Updates);
        }

        private defraimp_placeoforigin SeedPlace(int? recordsSinceLastCheck)
        {
            var place = PlaceOfOriginTestData.Place(recordsSinceLastCheck: recordsSinceLastCheck);
            this.dataverse.Seed(place);
            return place;
        }

        private defraimp_importapplication Application(Guid? placeId, bool? movedToCompletion, int? outcome)
        {
            var application = new defraimp_importapplication
            {
                Id = this.applicationId,
                defraimp_MovetoCompletion = movedToCompletion,
                defraimp_InspectionOutcome = (defraimp_importapplication_defraimp_inspectionoutcome?)outcome,
            };
            if (placeId.HasValue)
            {
                application.defraimp_PlaceofOriginid = PlaceOfOriginTestData.PlaceReference(placeId.Value);
            }

            return application;
        }

        private Entity LateBound(defraimp_importapplication application)
        {
            var entity = new Entity(defraimp_importapplication.EntityLogicalName) { Id = application.Id };
            foreach (var attribute in application.Attributes.Where(attribute => attribute.Key != defraimp_importapplication.EntityLogicalName + "id"))
            {
                entity[attribute.Key] = attribute.Value;
            }

            return entity;
        }

        private void AssertCount(defraimp_placeoforigin place, int expected)
        {
            var update = Assert.Single(this.dataverse.Updates);
            Assert.Equal(place.Id, update.Id);
            Assert.Equal(expected, update.ToEntity<defraimp_placeoforigin>().defraimp_numberofapplicationssincelastinspection);
            Assert.Equal(expected, this.dataverse.Stored(place.Id).defraimp_numberofapplicationssincelastinspection);
        }
    }
}
