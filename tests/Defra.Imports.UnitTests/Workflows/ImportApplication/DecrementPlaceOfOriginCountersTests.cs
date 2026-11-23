namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.ImportApplication;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Microsoft.Xrm.Sdk.Workflow;
    using Xunit;

    // Characterises the activity through WorkflowInvoker, so that the same cases run before and after its migration.
    // Despite its name, the activity changes nothing: it reads the import application and its place of origin and stops.
    public sealed class DecrementPlaceOfOriginCountersTests : WorkflowActivityTestBase<DecrementPlaceOfOriginCounters>
    {
        private const string ImportApplicationInput = "ImportApplication";

        private readonly Guid applicationId = Guid.NewGuid();
        private readonly PlaceOfOriginDataverse dataverse = new PlaceOfOriginDataverse();

        public DecrementPlaceOfOriginCountersTests()
        {
            this.Runtime.Factory
                .Setup(factory => factory.CreateOrganizationService(this.Runtime.UserId))
                .Returns(this.dataverse.Service.Object);
        }

        [Fact]
        public void Activity_ImportApplicationInput_IsARequiredImportApplicationReference()
        {
            var property = typeof(DecrementPlaceOfOriginCounters).GetProperty(ImportApplicationInput);

            Assert.Equal(typeof(InArgument<EntityReference>), property.PropertyType);
            Assert.Equal("Import Application", property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(defraimp_importapplication.EntityLogicalName, property.GetCustomAttribute<ReferenceTargetAttribute>().EntityName);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheImportApplicationArgumentAndNoOutputs()
        {
            var arguments = typeof(DecrementPlaceOfOriginCounters)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .ToList();

            Assert.Equal(new[] { ImportApplicationInput }, arguments.Select(property => property.Name));
            Assert.Empty(arguments.Where(property => property.GetCustomAttribute<OutputAttribute>() != null));
        }

        [Fact]
        public void Invoke_WithoutTheImportApplication_FailsBeforeCallingTheService()
        {
            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(new Dictionary<string, object>());
        }

        [Fact]
        public void Invoke_WithAPlaceOfOrigin_ReadsTheApplicationsPlaceThenThePlaceAndWritesNothing()
        {
            var place = PlaceOfOriginTestData.Place(5);
            this.dataverse.Seed(place, this.StoredApplication(place.Id));

            var outputs = this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Empty(outputs);
            Assert.Equal(
                new[] { "Retrieve:" + defraimp_importapplication.EntityLogicalName, "Query:" + PlaceOfOriginTestData.PlaceOfOriginTable },
                this.dataverse.Events);
            Assert.Empty(this.dataverse.Updates);
            Assert.Equal(5, this.dataverse.Stored(place.Id).defraimp_NumberofApplications);
        }

        [Fact]
        public void Invoke_WithAPlaceOfOrigin_RetrievesOnlyThePlaceOfOriginOfTheApplication()
        {
            var place = PlaceOfOriginTestData.Place(5);
            this.dataverse.Seed(place, this.StoredApplication(place.Id));

            this.Invoke(ImportApplicationInput, this.Reference());

            var columns = Assert.Single(this.dataverse.RetrieveColumns);
            Assert.False(columns.AllColumns);
            Assert.Equal(new[] { defraimp_importapplication.Fields.defraimp_PlaceofOriginid }, columns.Columns.ToArray());
        }

        [Fact]
        public void Invoke_WithAPlaceOfOriginThatCannotBeFound_ReadsItAndWritesNothing()
        {
            this.dataverse.Seed(this.StoredApplication(Guid.NewGuid()));

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(
                new[] { "Retrieve:" + defraimp_importapplication.EntityLogicalName, "Query:" + PlaceOfOriginTestData.PlaceOfOriginTable },
                this.dataverse.Events);
            Assert.Empty(this.dataverse.Updates);
        }

        // Suspected defect: an application with no place of origin fails with a null reference, after a single read.
        [Fact]
        public void Invoke_WithAnApplicationThatHasNoPlaceOfOrigin_FailsWithANullReferenceAfterOneRead()
        {
            this.dataverse.Seed(this.StoredApplication(null));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(ImportApplicationInput, this.Reference()));

            Assert.Contains(exception.Flatten(), inner => inner is NullReferenceException);
            Assert.Equal(new[] { "Retrieve:" + defraimp_importapplication.EntityLogicalName }, this.dataverse.Events);
        }

        [Fact]
        public void Invoke_WhenTheApplicationCannotBeRead_ReachesTheCallerUnchanged()
        {
            this.dataverse.Seed(this.StoredApplication(Guid.NewGuid()));
            this.dataverse.FailReadsOf(defraimp_importapplication.EntityLogicalName, new SimulatedFailureException("read failed"));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(ImportApplicationInput, this.Reference()));

            Assert.Contains(exception.Flatten(), inner => inner is SimulatedFailureException);
            Assert.Empty(this.dataverse.Updates);
        }

        [Fact]
        public void Invoke_WhenThePlaceOfOriginCannotBeRead_ReachesTheCallerUnchanged()
        {
            this.dataverse.Seed(this.StoredApplication(Guid.NewGuid()));
            this.dataverse.FailReadsOf(PlaceOfOriginTestData.PlaceOfOriginTable, new SimulatedFailureException("read failed"));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(ImportApplicationInput, this.Reference()));

            Assert.Contains(exception.Flatten(), inner => inner is SimulatedFailureException);
            Assert.Empty(this.dataverse.Updates);
        }

        private EntityReference Reference()
        {
            return new EntityReference(defraimp_importapplication.EntityLogicalName, this.applicationId);
        }

        private defraimp_importapplication StoredApplication(Guid? placeOfOriginId)
        {
            var application = new defraimp_importapplication { Id = this.applicationId };
            if (placeOfOriginId.HasValue)
            {
                application.defraimp_PlaceofOriginid = PlaceOfOriginTestData.PlaceReference(placeOfOriginId.Value);
            }

            return application;
        }
    }
}
