namespace Defra.Imports.UnitTests.Workflows.Utils
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.ServiceModel;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.Utils;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    public sealed class AssociateImportRecordToMatchRecordActivityTests : WorkflowActivityTestBase<AssociateImportRecordToMatchRecord>
    {
        private const string RelationshipInput = "RelationshipName";
        private const string MatchRecordInput = "MatchRecord";
        private const string ImportRecordInput = "ImportRecord";
        private const string SchemaName = "defraimp_importapplication_matchrecord";

        private readonly EntityReference matchRecord = new EntityReference("defraimp_matchrecord", Guid.NewGuid());
        private readonly EntityReference importRecord = new EntityReference(defraimp_importapplication.EntityLogicalName, Guid.NewGuid());
        private readonly IList<AssociateCall> associations;

        public AssociateImportRecordToMatchRecordActivityTests()
        {
            this.associations = this.Runtime.Service.RecordsAssociations();
        }

        [Theory]
        [InlineData(RelationshipInput, typeof(InArgument<string>), "Relationship Logical Name", null)]
        [InlineData(MatchRecordInput, typeof(InArgument<EntityReference>), "The Match Record", "defraimp_matchrecord")]
        [InlineData(ImportRecordInput, typeof(InArgument<EntityReference>), "Import Record", "defraimp_importapplication")]
        public void Activity_Input_IsARequiredArgumentWithItsRegisteredName(string name, Type type, string displayName, string referenceTarget)
        {
            var property = typeof(AssociateImportRecordToMatchRecord).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>()?.EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheThreeInputsAndNoOutputs()
        {
            var arguments = typeof(AssociateImportRecordToMatchRecord)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { ImportRecordInput, MatchRecordInput, RelationshipInput },
                arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(AssociateImportRecordToMatchRecord).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_ValidInputs_AssociatesTheMatchRecordWithTheImportRecordOnce()
        {
            this.Invoke(this.Inputs());

            var call = Assert.Single(this.associations);
            Assert.Equal(defraimp_importapplication.EntityLogicalName, call.EntityName);
            Assert.Equal(this.importRecord.Id, call.EntityId);
            Assert.Equal(SchemaName, call.Relationship.SchemaName);
            var related = Assert.Single(call.RelatedEntities);
            Assert.Same(this.matchRecord, related);
        }

        [Fact]
        public void Invoke_ValidInputs_UsesTheServiceOfTheExecutingUser()
        {
            this.Invoke(this.Inputs());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_ValidInputs_ReturnsNoOutputs()
        {
            var output = this.Invoke(this.Inputs());

            Assert.Empty(output);
        }

        [Fact]
        public void Invoke_EmptyRelationshipName_FailsAndCallsNothing()
        {
            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs(relationship: string.Empty)));

            Assert.Contains(exception.Flatten(), inner => inner is ArgumentException);
            Assert.Empty(this.associations);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(RelationshipInput)]
        [InlineData(MatchRecordInput)]
        [InlineData(ImportRecordInput)]
        public void Invoke_InputLeftOut_FailsAndCallsNothing(string omitted)
        {
            var inputs = this.Inputs();
            inputs.Remove(omitted);

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.associations);
        }

        [Theory]
        [InlineData(RelationshipInput)]
        [InlineData(MatchRecordInput)]
        [InlineData(ImportRecordInput)]
        public void Invoke_InputIsNull_FailsAndCallsNothing(string nulled)
        {
            var inputs = this.Inputs();
            inputs[nulled] = null;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.associations);
        }

        [Fact]
        public void Invoke_ServiceFault_IsNotCaughtAndReachesTheCallerUnchanged()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The records are already associated.");
            this.Runtime.Service
                .Setup(service => service.Associate(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<Relationship>(), It.IsAny<EntityReferenceCollection>()))
                .Throws(fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, fault));
        }

        private IDictionary<string, object> Inputs(string relationship = SchemaName, EntityReference matchRecord = null, EntityReference importRecord = null)
        {
            return new Dictionary<string, object>
            {
                { RelationshipInput, relationship },
                { MatchRecordInput, matchRecord ?? this.matchRecord },
                { ImportRecordInput, importRecord ?? this.importRecord },
            };
        }
    }
}
