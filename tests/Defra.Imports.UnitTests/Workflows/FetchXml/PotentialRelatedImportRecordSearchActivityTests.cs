namespace Defra.Imports.UnitTests.Workflows.FetchXml
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.MatchRecord;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // A short set of cases for the second FetchXML activity. The template and query cases are written once, through
    // CountRecordsByFetchXml. This one differs in its arguments, in how it builds the fetch, and in what it does with
    // the result: it associates the records found with the primary record instead of counting them.
    public sealed class PotentialRelatedImportRecordSearchActivityTests : WorkflowActivityTestBase<PotentialRelatedImportRecordSearch>
    {
        private const string ItahcInput = "ITAHC";
        private const string NotificationInput = "ImporterNotification";
        private const string Relationship = "defraimp_PotentiallyRelatedImportRecords";

        private readonly Guid matchRecordId = Guid.NewGuid();
        private readonly EntityReference itahc = new EntityReference("defraimp_itahc", Guid.NewGuid()) { Name = "ITAHC-1" };
        private readonly EntityReference notification = new EntityReference("defraimp_importernotification", Guid.NewGuid()) { Name = "CVEDA-1" };
        private readonly FetchXmlDataverse dataverse;
        private readonly IList<FetchXmlDataverse.AssociateRequest> associations;

        public PotentialRelatedImportRecordSearchActivityTests()
        {
            this.dataverse = new FetchXmlDataverse(this.Runtime.Service);
            this.associations = this.dataverse.AcceptsAssociations();
            this.Runtime.Context.SetupGet(context => context.PrimaryEntityName).Returns("defraimp_matchrecord");
            this.Runtime.Context.SetupGet(context => context.PrimaryEntityId).Returns(this.matchRecordId);
        }

        [Theory]
        [InlineData(ItahcInput, "ITAHC", "defraimp_itahc")]
        [InlineData(NotificationInput, "Importer Notification", "defraimp_importernotification")]
        public void Activity_Input_IsARequiredReferenceWithItsRegisteredName(string name, string displayName, string referenceTarget)
        {
            var property = typeof(PotentialRelatedImportRecordSearch).GetProperty(name);

            Assert.Equal(typeof(InArgument<EntityReference>), property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>().EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheTwoInputsAndNoOutputs()
        {
            var arguments = typeof(PotentialRelatedImportRecordSearch)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(new[] { ItahcInput, NotificationInput }, arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(PotentialRelatedImportRecordSearch).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_RecordsFound_FetchesThemByEitherPrimaryRecordThenAssociatesThemWithThePrimaryRecord()
        {
            var first = new Entity("defraimp_importapplication", Guid.NewGuid());
            var second = new Entity("defraimp_importapplication", Guid.NewGuid());
            this.dataverse.WithResults(first, second);

            var output = this.Invoke(this.Inputs());

            Assert.Empty(output);
            Assert.Equal(
                "<fetch version='1.0' output-format='xml - platform' mapping='logical' distinct='false'>"
                + "<entity name='defraimp_importapplication'><filter type='or'>"
                + "<condition attribute='defraimp_primaryitahcid' operator='eq' uiname='ITAHC-1' uitype='defraimp_itahc' value='{" + this.itahc.Id + "}' />"
                + "<condition attribute='defraimp_primaryimporternotificationid' operator='eq' uiname='CVEDA-1' uitype='defraimp_importernotification' value='{" + this.notification.Id + "}'/>"
                + "</filter></entity></fetch>",
                Assert.Single(this.dataverse.FetchXml));
            var association = Assert.Single(this.associations);
            Assert.Equal("defraimp_matchrecord", association.EntityName);
            Assert.Equal(this.matchRecordId, association.Id);
            Assert.Equal(Relationship, association.Relationship);
            Assert.Equal(2, association.Related.Count);
            Assert.Equal("defraimp_importapplication", association.Related[0].LogicalName);
            Assert.Equal(first.Id, association.Related[0].Id);
            Assert.Equal(second.Id, association.Related[1].Id);
            Assert.Equal(new[] { "RetrieveMultiple", "Associate" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_RecordsFound_UsesTheServiceOfTheExecutingUser()
        {
            this.dataverse.WithResults(new Entity("defraimp_importapplication", Guid.NewGuid()));

            this.Invoke(this.Inputs());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_NoRecordsFound_AssociatesNothing()
        {
            this.dataverse.WithResults();

            this.Invoke(this.Inputs());

            Assert.Empty(this.associations);
            Assert.Equal(new[] { "RetrieveMultiple" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_ReferencesWithNoNames_AreFetchedWithEmptyNames()
        {
            this.dataverse.WithResults();

            this.Invoke(this.Inputs(new EntityReference("defraimp_itahc", this.itahc.Id), new EntityReference("defraimp_importernotification", this.notification.Id)));

            var fetch = Assert.Single(this.dataverse.FetchXml);
            Assert.Contains("uiname='' uitype='defraimp_itahc' value='{" + this.itahc.Id + "}'", fetch);
            Assert.Contains("uiname='' uitype='defraimp_importernotification' value='{" + this.notification.Id + "}'", fetch);
        }

        [Fact]
        public void Invoke_FetchHoldsNoPlaceholders_SoThePrimaryRecordIsNotRead()
        {
            this.dataverse.WithResults();

            this.Invoke(this.Inputs());

            Assert.Empty(this.dataverse.Retrieves);
        }

        [Fact]
        public void Invoke_NameWithAnApostrophe_IsPlacedInTheFetchWithoutEscaping()
        {
            // Suspected defect, preserved: the names are interpolated into the XML as they are, so a name with an
            // apostrophe or markup yields a fetch that is malformed or altered. Delete this test when it is decided.
            this.dataverse.WithResults();

            this.Invoke(this.Inputs(new EntityReference("defraimp_itahc", this.itahc.Id) { Name = "O'Brien" }, this.notification));

            Assert.Contains("uiname='O'Brien'", Assert.Single(this.dataverse.FetchXml));
        }

        [Theory]
        [InlineData(ItahcInput)]
        [InlineData(NotificationInput)]
        public void Invoke_InputLeftOut_FailsAndCallsNothing(string omitted)
        {
            var inputs = this.Inputs();
            inputs.Remove(omitted);

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
        }

        [Theory]
        [InlineData(ItahcInput)]
        [InlineData(NotificationInput)]
        public void Invoke_InputIsNull_FailsAndCallsNothing(string nulled)
        {
            var inputs = this.Inputs();
            inputs[nulled] = null;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
        }

        [Fact]
        public void Invoke_FetchFails_TheFailureReachesTheCallerAndNothingIsAssociated()
        {
            var failure = new SimulatedFailureException("The fetch failed.");
            this.dataverse.WithFailingFetch(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, failure));
            Assert.Empty(this.associations);
        }

        [Fact]
        public void Invoke_AssociationFails_TheFailureReachesTheCallerUnchanged()
        {
            var failure = new SimulatedFailureException("The association failed.");
            this.dataverse.WithResults(new Entity("defraimp_importapplication", Guid.NewGuid()));
            this.dataverse.FailsAssociations(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, failure));
        }

        private IDictionary<string, object> Inputs(EntityReference itahc = null, EntityReference notification = null)
        {
            return new Dictionary<string, object>
            {
                { ItahcInput, itahc ?? this.itahc },
                { NotificationInput, notification ?? this.notification },
            };
        }
    }
}
