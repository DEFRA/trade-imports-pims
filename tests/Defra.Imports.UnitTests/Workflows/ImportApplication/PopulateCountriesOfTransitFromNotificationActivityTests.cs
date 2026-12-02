namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.ImportApplication;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // Characterises PopulateCountriesOfTransitFromNotification through the activity, so that the same tests run before
    // and after its migration. The activity replaces the countries linked to an import record with those linked to an
    // importer notification. Reads are set up with ReturnsRecords, which answers a legacy RetrieveMultiple and a LINQ
    // Execute alike, so the set-up does not change across the migration.
    public sealed class PopulateCountriesOfTransitFromNotificationActivityTests : WorkflowActivityTestBase<PopulateCountriesOfTransitFromNotification>
    {
        private const string NotificationInput = "Notification";
        private const string ImportRecordInput = "ImportRecord";
        private const string RelationshipName = "defraimp_defraimp_importapplication_defra_country";
        private const string ImportRecordLinkTable = "defraimp_importapplication_defra_country";
        private const string NotificationLinkTable = "defraimp_importernotification_countriesoftransit";

        private readonly EntityReference notification = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());
        private readonly EntityReference importRecord = new EntityReference(defraimp_importapplication.EntityLogicalName, Guid.NewGuid());

        [Theory]
        [InlineData(NotificationInput, "Importer Notification to populate transit countries from", "defraimp_importernotification")]
        [InlineData(ImportRecordInput, "Importer Record to populate transit countries to", "defraimp_importapplication")]
        public void Activity_Input_IsARequiredEntityReferenceWithItsRegisteredName(string name, string displayName, string referenceTarget)
        {
            var property = typeof(PopulateCountriesOfTransitFromNotification).GetProperty(name);

            Assert.Equal(typeof(InArgument<EntityReference>), property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>().EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheTwoInputsAndNoOutputs()
        {
            var arguments = typeof(PopulateCountriesOfTransitFromNotification)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { ImportRecordInput, NotificationInput },
                arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(PopulateCountriesOfTransitFromNotification).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_WithCountriesOnBothSides_ReadsDisassociatesReadsThenAssociates()
        {
            this.ReturnsImportRecordLinks(this.Link(Guid.NewGuid()));
            this.ReturnsNotificationLinks(this.Link(Guid.NewGuid()));
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Invoke(this.Inputs());

            Assert.Equal(
                new[] { "read:" + ImportRecordLinkTable, "disassociate", "read:" + NotificationLinkTable, "associate" },
                this.Calls());
        }

        [Fact]
        public void Invoke_ReadsTheExistingCountriesOfTheImportRecordByIdentifier()
        {
            var queries = this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks();

            this.Invoke(this.Inputs());

            var query = Assert.Single(queries);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal("defraimp_importapplicationid", condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(this.importRecord.Id, Assert.Single(condition.Values));
            Assert.Equal(new[] { "defra_countryid" }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void Invoke_ReadsTheCountriesOfTheNotificationByIdentifier()
        {
            this.ReturnsImportRecordLinks();
            var queries = this.ReturnsNotificationLinks();

            this.Invoke(this.Inputs());

            var query = Assert.Single(queries);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal("defraimp_importernotificationid", condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(this.notification.Id, Assert.Single(condition.Values));
            Assert.Equal(new[] { "defra_countryid" }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void Invoke_DisassociatesEveryExistingCountryOfTheImportRecord()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            this.ReturnsImportRecordLinks(this.Link(first), this.Link(second));
            this.ReturnsNotificationLinks();
            var disassociations = this.RecordsDisassociations();

            this.Invoke(this.Inputs());

            var call = Assert.Single(disassociations);
            Assert.Equal(defraimp_importapplication.EntityLogicalName, call.EntityName);
            Assert.Equal(this.importRecord.Id, call.EntityId);
            Assert.Equal(RelationshipName, call.Relationship.SchemaName);
            Assert.Equal(new[] { first, second }, call.RelatedEntities.Select(reference => reference.Id));
            Assert.All(call.RelatedEntities, reference => Assert.Equal(defra_country.EntityLogicalName, reference.LogicalName));
        }

        [Fact]
        public void Invoke_AssociatesEveryCountryOfTheNotificationWithTheImportRecord()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks(this.Link(first), this.Link(second));
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Invoke(this.Inputs());

            var call = Assert.Single(associations);
            Assert.Equal(defraimp_importapplication.EntityLogicalName, call.EntityName);
            Assert.Equal(this.importRecord.Id, call.EntityId);
            Assert.Equal(RelationshipName, call.Relationship.SchemaName);
            Assert.Equal(new[] { first, second }, call.RelatedEntities.Select(reference => reference.Id));
            Assert.All(call.RelatedEntities, reference => Assert.Equal(defra_country.EntityLogicalName, reference.LogicalName));
            Assert.All(call.RelatedEntities, reference => Assert.Null(reference.Name));
        }

        [Fact]
        public void Invoke_UsesTheTableOfTheImportRecordArgumentForTheRequests()
        {
            var other = new EntityReference("defraimp_otherrecord", Guid.NewGuid());
            this.ReturnsImportRecordLinks(this.Link(Guid.NewGuid()));
            this.ReturnsNotificationLinks(this.Link(Guid.NewGuid()));
            var disassociations = this.RecordsDisassociations();
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Invoke(this.Inputs(importRecord: other));

            Assert.Equal("defraimp_otherrecord", Assert.Single(disassociations).EntityName);
            Assert.Equal(other.Id, Assert.Single(disassociations).EntityId);
            Assert.Equal("defraimp_otherrecord", Assert.Single(associations).EntityName);
            Assert.Equal(other.Id, Assert.Single(associations).EntityId);
        }

        [Fact]
        public void Invoke_WhenTheImportRecordHasNoCountries_DoesNotDisassociate()
        {
            var found = Guid.NewGuid();
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks(this.Link(found));
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Invoke(this.Inputs());

            Assert.Equal(
                new[] { "read:" + ImportRecordLinkTable, "read:" + NotificationLinkTable, "associate" },
                this.Calls());
            Assert.Equal(found, Assert.Single(Assert.Single(associations).RelatedEntities).Id);
        }

        [Fact]
        public void Invoke_WhenTheNotificationHasNoCountries_OnlyDisassociates()
        {
            var existing = Guid.NewGuid();
            this.ReturnsImportRecordLinks(this.Link(existing));
            this.ReturnsNotificationLinks();
            var disassociations = this.RecordsDisassociations();

            this.Invoke(this.Inputs());

            Assert.Equal(
                new[] { "read:" + ImportRecordLinkTable, "disassociate", "read:" + NotificationLinkTable },
                this.Calls());
            Assert.Equal(existing, Assert.Single(Assert.Single(disassociations).RelatedEntities).Id);
        }

        [Fact]
        public void Invoke_WhenNeitherHasCountries_ReadsTwiceAndWritesNothing()
        {
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks();

            this.Invoke(this.Inputs());

            Assert.Equal(
                new[] { "read:" + ImportRecordLinkTable, "read:" + NotificationLinkTable },
                this.Calls());
        }

        [Fact]
        public void Invoke_WhenACountryIsAlreadyLinked_DisassociatesAndAssociatesItAgain()
        {
            var country = Guid.NewGuid();
            this.ReturnsImportRecordLinks(this.Link(country));
            this.ReturnsNotificationLinks(this.Link(country));
            var disassociations = this.RecordsDisassociations();
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Invoke(this.Inputs());

            Assert.Equal(country, Assert.Single(Assert.Single(disassociations).RelatedEntities).Id);
            Assert.Equal(country, Assert.Single(Assert.Single(associations).RelatedEntities).Id);
        }

        [Fact]
        public void Invoke_ValidInputs_UsesTheServiceOfTheExecutingUser()
        {
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks();

            this.Invoke(this.Inputs());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_ValidInputs_ReturnsNoOutputs()
        {
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks();

            var output = this.Invoke(this.Inputs());

            Assert.Empty(output);
        }

        [Theory]
        [InlineData(NotificationInput)]
        [InlineData(ImportRecordInput)]
        public void Invoke_InputLeftOut_FailsAndCallsNothing(string omitted)
        {
            var inputs = this.Inputs();
            inputs.Remove(omitted);

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
        }

        [Theory]
        [InlineData(NotificationInput)]
        [InlineData(ImportRecordInput)]
        public void Invoke_InputIsNull_FailsAndCallsNothing(string nulled)
        {
            var inputs = this.Inputs();
            inputs[nulled] = null;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
        }

        [Fact]
        public void Invoke_WhenReadingTheExistingCountriesFails_SurfacesTheFailureWithoutWriting()
        {
            this.ReadFails(ImportRecordLinkTable, "The read failed.");

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains("The read failed.", exception.ToString());
            Assert.Equal(new[] { "read:" + ImportRecordLinkTable }, this.Calls());
        }

        [Fact]
        public void Invoke_WhenDisassociatingFails_SurfacesTheFailureWithoutReadingTheNotificationOrAssociating()
        {
            this.ReturnsImportRecordLinks(this.Link(Guid.NewGuid()));
            this.Runtime.Service
                .Setup(service => service.Disassociate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Throws(new InvalidOperationException("The disassociate failed."));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains("The disassociate failed.", exception.ToString());
            Assert.Equal(new[] { "read:" + ImportRecordLinkTable, "disassociate" }, this.Calls());
        }

        [Fact]
        public void Invoke_WhenReadingTheNotificationCountriesFails_SurfacesTheFailureAfterDisassociating()
        {
            this.ReturnsImportRecordLinks(this.Link(Guid.NewGuid()));
            this.RecordsDisassociations();
            this.ReadFails(NotificationLinkTable, "The notification read failed.");

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains("The notification read failed.", exception.ToString());
            Assert.Equal(
                new[] { "read:" + ImportRecordLinkTable, "disassociate", "read:" + NotificationLinkTable },
                this.Calls());
        }

        [Fact]
        public void Invoke_WhenAssociatingFails_SurfacesTheFailure()
        {
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks(this.Link(Guid.NewGuid()));
            this.Runtime.Service
                .Setup(service => service.Associate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Throws(new InvalidOperationException("The associate failed."));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains("The associate failed.", exception.ToString());
        }

        // Pins a suspected defect: a link row that holds no country is read as the empty identifier, and the empty
        // identifier is disassociated. Delete this test deliberately if that is changed.
        [Fact]
        public void Invoke_WhenAnExistingLinkHoldsNoCountry_DisassociatesTheEmptyIdentifier()
        {
            this.ReturnsImportRecordLinks(new Entity(ImportRecordLinkTable, Guid.NewGuid()));
            this.ReturnsNotificationLinks();
            var disassociations = this.RecordsDisassociations();

            this.Invoke(this.Inputs());

            Assert.Equal(Guid.Empty, Assert.Single(Assert.Single(disassociations).RelatedEntities).Id);
        }

        // Pins a suspected defect: a link row that holds no country is read as the empty identifier, and the empty
        // identifier is associated. Delete this test deliberately if that is changed.
        [Fact]
        public void Invoke_WhenANotificationLinkHoldsNoCountry_AssociatesTheEmptyIdentifier()
        {
            this.ReturnsImportRecordLinks();
            this.ReturnsNotificationLinks(new Entity(NotificationLinkTable, Guid.NewGuid()));
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Invoke(this.Inputs());

            Assert.Equal(Guid.Empty, Assert.Single(Assert.Single(associations).RelatedEntities).Id);
        }

        private static string Describe(IInvocation invocation)
        {
            switch (invocation.Method.Name)
            {
                case nameof(IOrganizationService.RetrieveMultiple):
                    return "read:" + ((QueryExpression)invocation.Arguments[0]).EntityName;
                case nameof(IOrganizationService.Execute):
                    return invocation.Arguments[0] is RetrieveMultipleRequest request
                        ? "read:" + ((QueryExpression)request.Query).EntityName
                        : "execute";
                case nameof(IOrganizationService.Disassociate):
                    return "disassociate";
                case nameof(IOrganizationService.Associate):
                    return "associate";
                default:
                    return invocation.Method.Name;
            }
        }

        // The service calls in the order received, with a read named for its table, whichever way it was sent.
        private IList<string> Calls()
        {
            return this.Runtime.Service.Invocations.Select(Describe).ToList();
        }

        // Accepts every Disassociate on the strict service and records it. Disassociate has one shape, so the same
        // set-up serves the legacy and the migrated activity.
        private IList<AssociateCall> RecordsDisassociations()
        {
            var calls = new List<AssociateCall>();
            this.Runtime.Service
                .Setup(service => service.Disassociate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Callback<string, Guid, Relationship, EntityReferenceCollection>(
                    (entityName, entityId, relationship, related) => calls.Add(new AssociateCall(entityName, entityId, relationship, related.ToList())));
            return calls;
        }

        private IList<QueryExpression> ReturnsImportRecordLinks(params Entity[] links)
        {
            return this.Runtime.Service.ReturnsRecords(ImportRecordLinkTable, links);
        }

        private IList<QueryExpression> ReturnsNotificationLinks(params Entity[] links)
        {
            return this.Runtime.Service.ReturnsRecords(NotificationLinkTable, links);
        }

        private void ReadFails(string logicalName, string message)
        {
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.Is<QueryBase>(query => query is QueryExpression && ((QueryExpression)query).EntityName == logicalName)))
                .Throws(new InvalidOperationException(message));
            this.Runtime.Service
                .Setup(service => service.Execute(It.Is<OrganizationRequest>(request => request is RetrieveMultipleRequest && ((QueryExpression)((RetrieveMultipleRequest)request).Query).EntityName == logicalName)))
                .Throws(new InvalidOperationException(message));
        }

        private Entity Link(Guid countryId)
        {
            var link = new Entity(ImportRecordLinkTable, Guid.NewGuid());
            link["defra_countryid"] = countryId;
            return link;
        }

        private IDictionary<string, object> Inputs(EntityReference notification = null, EntityReference importRecord = null)
        {
            return new Dictionary<string, object>
            {
                { NotificationInput, notification ?? this.notification },
                { ImportRecordInput, importRecord ?? this.importRecord },
            };
        }
    }
}
