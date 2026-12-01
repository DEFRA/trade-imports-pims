namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    // Characterises PopulateCountriesOfTransit through the plug-in, so that the same tests run before and after its
    // migration. The registered steps are a post-operation Create (asynchronous) and a post-operation Update
    // (synchronous, filtering on defraimp_routetransitingstates). Reads are set up with ReturnsRecords, which answers a
    // legacy RetrieveMultiple and a LINQ Execute alike.
    public sealed class PopulateCountriesOfTransitTests : PluginTestBase<PopulateCountriesOfTransit>
    {
        private const string RelationshipName = "defraimp_ImporterNotification_CountriesofTransit";
        private const string IntersectTable = "defraimp_importernotification_countriesoftransit";

        private readonly Guid notificationId = Guid.NewGuid();

        [Theory]
        [InlineData("Create", PluginModes.Asynchronous)]
        [InlineData("Update", PluginModes.Synchronous)]
        public void Execute_OnTheRegisteredSteps_ReplacesTheCountriesOfTransit(string message, int mode)
        {
            var existing = Guid.NewGuid();
            var found = Guid.NewGuid();
            this.ForPostOperation(message, mode).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable, this.ExistingRow(existing));
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(found));
            var disassociations = this.RecordsDisassociations();
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Equal(existing, Assert.Single(Assert.Single(disassociations).RelatedEntities).Id);
            Assert.Equal(found, Assert.Single(Assert.Single(associations).RelatedEntities).Id);
        }

        [Fact]
        public void Execute_WithRouteTransitingStates_ReadsDisassociatesReadsThenAssociates()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable, this.ExistingRow(Guid.NewGuid()));
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(Guid.NewGuid()));
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Equal(
                new[] { "read:" + IntersectTable, "disassociate", "read:" + defra_country.EntityLogicalName, "associate" },
                this.Calls());
        }

        [Fact]
        public void Execute_ReadsTheExistingCountriesOfTheNotificationByIdentifier()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            var queries = this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var query = Assert.Single(queries);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_ImporterNotification_CountriesofTransit.Fields.defraimp_importernotificationid, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(this.notificationId, Assert.Single(condition.Values));
            Assert.Equal(
                new[] { "defra_countryid", "defraimp_importernotificationid" }.OrderBy(name => name, StringComparer.Ordinal),
                query.ColumnSet.Columns.OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void Execute_DisassociatesEveryExistingCountryOfTheNotification()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable, this.ExistingRow(first), this.ExistingRow(second));
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            var disassociations = this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var call = Assert.Single(disassociations);
            Assert.Equal(defraimp_ImporterNotification.EntityLogicalName, call.EntityName);
            Assert.Equal(this.notificationId, call.EntityId);
            Assert.Equal(RelationshipName, call.Relationship.SchemaName);
            Assert.Equal(new[] { first, second }, call.RelatedEntities.Select(reference => reference.Id));
            Assert.All(call.RelatedEntities, reference => Assert.Equal(defra_country.EntityLogicalName, reference.LogicalName));
        }

        [Fact]
        public void Execute_QueriesTheCountriesForTheirIdentifierOnly()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            var queries = this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var query = Assert.Single(queries);
            Assert.Equal(new[] { defra_country.Fields.defra_countryId }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void Execute_WithSeveralEntries_MatchesEachByCodeOrNameAfterTrimmingIt()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification(" GB, FRA ,United Kingdom "));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            var queries = this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var query = Assert.Single(queries);
            Assert.Equal(
                new[]
                {
                    Tuple.Create(defra_country.Fields.defra_isocodealpha2, "GB"),
                    Tuple.Create(defra_country.Fields.defra_isocodealpha3, "FRA"),
                    Tuple.Create(defra_country.Fields.defra_name, "United Kingdom"),
                },
                query.GetAllConditions().Select(condition => Tuple.Create(condition.AttributeName, (string)Assert.Single(condition.Values))));
            Assert.All(query.GetAllConditions(), condition => Assert.Equal(ConditionOperator.Equal, condition.Operator));
        }

        [Fact]
        public void Execute_WithSeveralEntries_MatchesAnyOfThem()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB,FR"));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            var queries = this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var query = Assert.Single(queries);
            Assert.Equal(2, query.GetAllConditions().Count);
            Assert.All(
                FilterGroups(query.Criteria).Where(filter => filter.Conditions.Count > 1),
                filter => Assert.Equal(LogicalOperator.Or, filter.FilterOperator));
        }

        [Theory]
        [InlineData("G", defra_country.Fields.defra_name)]
        [InlineData("GB", defra_country.Fields.defra_isocodealpha2)]
        [InlineData("GBR", defra_country.Fields.defra_isocodealpha3)]
        [InlineData("GBRX", defra_country.Fields.defra_name)]
        [InlineData("  GB  ", defra_country.Fields.defra_isocodealpha2)]
        public void Execute_ChoosesTheCountryAttributeFromTheLengthOfTheTrimmedEntry(string entry, string expectedAttribute)
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification(entry));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            var queries = this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var condition = Assert.Single(Assert.Single(queries).GetAllConditions());
            Assert.Equal(expectedAttribute, condition.AttributeName);
            Assert.Equal(entry.Trim(), Assert.Single(condition.Values));
        }

        [Fact]
        public void Execute_AssociatesTheCountriesFoundWithTheNotification()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB,FR"));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(first), this.Country(second));
            this.RecordsDisassociations();
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Execute();

            var call = Assert.Single(associations);
            Assert.Equal(defraimp_ImporterNotification.EntityLogicalName, call.EntityName);
            Assert.Equal(this.notificationId, call.EntityId);
            Assert.Equal(RelationshipName, call.Relationship.SchemaName);
            Assert.Equal(new[] { first, second }, call.RelatedEntities.Select(reference => reference.Id));
            Assert.All(call.RelatedEntities, reference => Assert.Equal(defra_country.EntityLogicalName, reference.LogicalName));
        }

        [Fact]
        public void Execute_WithALateBoundTarget_ReplacesTheCountriesInTheSameWay()
        {
            var found = Guid.NewGuid();
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, this.notificationId);
            target[defraimp_ImporterNotification.Fields.defraimp_routetransitingstates] = "GB";
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(target);
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(found));
            var disassociations = this.RecordsDisassociations();
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Equal(this.notificationId, Assert.Single(disassociations).EntityId);
            var call = Assert.Single(associations);
            Assert.Equal(defraimp_ImporterNotification.EntityLogicalName, call.EntityName);
            Assert.Equal(this.notificationId, call.EntityId);
            Assert.Equal(found, Assert.Single(call.RelatedEntities).Id);
        }

        [Fact]
        public void Execute_ChangesNothingOnTheTarget()
        {
            var target = this.Notification("GB");
            target.defraimp_Name = "Notification";
            var before = target.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(target);
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(Guid.NewGuid()));
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Equal(before.OrderBy(pair => pair.Key, StringComparer.Ordinal), target.Attributes.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        }

        [Theory]
        [InlineData("Create", PluginModes.Asynchronous)]
        [InlineData("Update", PluginModes.Synchronous)]
        public void Execute_WithNoRouteTransitingStates_ReadsAndWritesNothing(string message, int mode)
        {
            var target = new defraimp_ImporterNotification { Id = this.notificationId, defraimp_Name = "Notification" };
            this.ForPostOperation(message, mode).WithTarget(target);

            this.Execute();

            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WhenReadingTheExistingCountriesFails_SurfacesTheFailureAndChangesNothing()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.ReadFails(IntersectTable, "The read failed.");

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The read failed.", exception.ToString());
            Assert.Equal(new[] { "read:" + IntersectTable }, this.Calls());
        }

        [Fact]
        public void Execute_WhenDisassociatingFails_SurfacesTheFailureWithoutReadingCountriesOrAssociating()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable, this.ExistingRow(Guid.NewGuid()));
            this.Runtime.Service
                .Setup(service => service.Disassociate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Throws(new InvalidOperationException("The disassociate failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The disassociate failed.", exception.ToString());
            Assert.Equal(new[] { "read:" + IntersectTable, "disassociate" }, this.Calls());
        }

        [Fact]
        public void Execute_WhenReadingTheCountriesFails_SurfacesTheFailureAfterDisassociating()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.RecordsDisassociations();
            this.ReadFails(defra_country.EntityLogicalName, "The country read failed.");

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The country read failed.", exception.ToString());
            Assert.Equal(
                new[] { "read:" + IntersectTable, "disassociate", "read:" + defra_country.EntityLogicalName },
                this.Calls());
        }

        [Fact]
        public void Execute_WhenAssociatingFails_SurfacesTheFailure()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(Guid.NewGuid()));
            this.RecordsDisassociations();
            this.Runtime.Service
                .Setup(service => service.Associate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Throws(new InvalidOperationException("The associate failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The associate failed.", exception.ToString());
        }

        // Suspected defect: Disassociate is called even when the notification has no countries, so Dataverse receives an
        // empty collection. Whether it accepts one is not verified. Delete this test when the defect is decided.
        [Fact]
        public void Execute_WithNoExistingCountries_StillDisassociatesAnEmptyCollection()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName, this.Country(Guid.NewGuid()));
            var disassociations = this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Empty(Assert.Single(disassociations).RelatedEntities);
        }

        // Suspected defect: Associate is called even when no country matches, so Dataverse receives an empty collection.
        // Whether it accepts one is not verified. Delete this test when the defect is decided.
        [Fact]
        public void Execute_WithNoMatchingCountries_StillAssociatesAnEmptyCollection()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("XX"));
            this.Runtime.Service.ReturnsRecords(IntersectTable, this.ExistingRow(Guid.NewGuid()));
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            var associations = this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Empty(Assert.Single(associations).RelatedEntities);
        }

        // Suspected defect: an empty entry (a trailing comma, a doubled comma or an empty value) is looked up as a
        // country name of "", and an empty value still replaces the existing countries. Delete this test when the
        // defect is decided.
        [Theory]
        [InlineData("")]
        [InlineData("GB,")]
        [InlineData("GB,,FR")]
        public void Execute_WithAnEmptyEntry_QueriesACountryNameOfNothing(string states)
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification(states));
            this.Runtime.Service.ReturnsRecords(IntersectTable);
            var queries = this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Contains(
                Assert.Single(queries).GetAllConditions(),
                condition => condition.AttributeName == defra_country.Fields.defra_name && (string)Assert.Single(condition.Values) == string.Empty);
        }

        // Suspected defect: an existing row without a country identifier is disassociated as the empty identifier.
        // Delete this test when the defect is decided.
        [Fact]
        public void Execute_WithAnExistingRowWithoutACountry_DisassociatesTheEmptyIdentifier()
        {
            this.ForPostOperation("Update", PluginModes.Synchronous).WithTarget(this.Notification("GB"));
            this.Runtime.Service.ReturnsRecords(IntersectTable, new Entity(IntersectTable));
            this.Runtime.Service.ReturnsRecords(defra_country.EntityLogicalName);
            var disassociations = this.RecordsDisassociations();
            this.Runtime.Service.RecordsAssociations();

            this.Execute();

            Assert.Equal(Guid.Empty, Assert.Single(Assert.Single(disassociations).RelatedEntities).Id);
        }

        private static IEnumerable<FilterExpression> FilterGroups(FilterExpression filter)
        {
            yield return filter;
            foreach (var child in filter.Filters.SelectMany(FilterGroups))
            {
                yield return child;
            }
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
        // set-up serves the legacy and the migrated plug-in.
        private IList<AssociateCall> RecordsDisassociations()
        {
            var calls = new List<AssociateCall>();
            this.Runtime.Service
                .Setup(service => service.Disassociate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Callback<string, Guid, Relationship, EntityReferenceCollection>(
                    (entityName, entityId, relationship, related) => calls.Add(new AssociateCall(entityName, entityId, relationship, related.ToList())));
            return calls;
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

        private PluginRuntime ForPostOperation(string message, int mode)
        {
            return this.Runtime.ForStep(message, defraimp_ImporterNotification.EntityLogicalName, PluginStages.PostOperation, mode);
        }

        private defraimp_ImporterNotification Notification(string routeTransitingStates)
        {
            return new defraimp_ImporterNotification { Id = this.notificationId, defraimp_routetransitingstates = routeTransitingStates };
        }

        private Entity ExistingRow(Guid countryId)
        {
            var row = new Entity(IntersectTable, Guid.NewGuid());
            row[defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid] = countryId;
            row[defraimp_ImporterNotification_CountriesofTransit.Fields.defraimp_importernotificationid] = this.notificationId;
            return row;
        }

        private defra_country Country(Guid id)
        {
            return new defra_country { Id = id, defra_countryId = id };
        }
    }
}
