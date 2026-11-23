namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    // Characterises PopulateImpType through the plug-in, so that the same tests run before and after its migration.
    // The service set-up (ReturnsRecords) answers a legacy RetrieveMultiple and a LINQ Execute alike.
    public sealed class PopulateImpTypeTests : PluginTestBase<PopulateImpType>
    {
        private const string Code = "CVEDA";

        private readonly Guid notificationId = Guid.NewGuid();
        private readonly Guid impTypeId = Guid.NewGuid();

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        public void Execute_OnTheRegisteredSteps_SetsTheImpTypeLookupFromTheMatchingCode(string message)
        {
            var target = this.Notification(Code);
            this.ForPreOperation(message).WithTarget(target);
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName, this.ImpType());

            this.Execute();

            Assert.Equal(this.impTypeId, target.defraimp_imptypeid.Id);
            Assert.Equal(defraimp_imptype.EntityLogicalName, target.defraimp_imptypeid.LogicalName);
        }

        [Fact]
        public void Execute_WithAMatchingCode_QueriesTheImpTypesByCodeForTheirIdentifierOnly()
        {
            this.ForPreOperation("Create").WithTarget(this.Notification(Code));
            var queries = this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName, this.ImpType());

            this.Execute();

            var query = Assert.Single(queries);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_imptype.Fields.defraimp_code, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(Code, Assert.Single(condition.Values));
            Assert.Equal(new[] { defraimp_imptype.Fields.defraimp_imptypeId }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void Execute_WithAMatchingCode_ChangesOnlyTheImpTypeLookupOfTheTarget()
        {
            var target = this.Notification(Code);
            target.defraimp_Name = "Notification";
            var before = target.Attributes.Keys.ToList();
            this.ForPreOperation("Create").WithTarget(target);
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName, this.ImpType());

            this.Execute();

            Assert.Equal(
                before.Concat(new[] { defraimp_ImporterNotification.Fields.defraimp_imptypeid }).OrderBy(key => key, StringComparer.Ordinal),
                target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal(Code, target.defraimp_ImpType);
            Assert.Equal("Notification", target.defraimp_Name);
        }

        [Fact]
        public void Execute_WithAMatchingCode_ReadsOnceAndWritesNothing()
        {
            this.ForPreOperation("Create").WithTarget(this.Notification(Code));
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName, this.ImpType());

            this.Execute();

            this.Runtime.Service.VerifyQueried(defraimp_imptype.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAnExistingLookup_ReplacesItWithTheMatch()
        {
            var target = this.Notification(Code);
            target.defraimp_imptypeid = new EntityReference(defraimp_imptype.EntityLogicalName, Guid.NewGuid());
            this.ForPreOperation("Update").WithTarget(target);
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName, this.ImpType());

            this.Execute();

            Assert.Equal(this.impTypeId, target.defraimp_imptypeid.Id);
        }

        [Fact]
        public void Execute_WithNoMatchingImpType_LeavesTheLookupUnsetAfterOneRead()
        {
            var target = this.Notification(Code);
            this.ForPreOperation("Create").WithTarget(target);
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName);

            this.Execute();

            Assert.Null(target.defraimp_imptypeid);
            this.Runtime.Service.VerifyQueried(defraimp_imptype.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithNoMatchingImpType_KeepsAnExistingLookup()
        {
            var existing = new EntityReference(defraimp_imptype.EntityLogicalName, Guid.NewGuid());
            var target = this.Notification(Code);
            target.defraimp_imptypeid = existing;
            this.ForPreOperation("Update").WithTarget(target);
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName);

            this.Execute();

            Assert.Same(existing, target.defraimp_imptypeid);
        }

        [Fact]
        public void Execute_WithNoCode_ReadsAndWritesNothing()
        {
            var target = new defraimp_ImporterNotification { Id = this.notificationId };
            this.ForPreOperation("Update").WithTarget(target);

            this.Execute();

            Assert.Null(target.defraimp_imptypeid);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAnExistingLookupAndNoCode_KeepsTheLookupAndReadsNothing()
        {
            var existing = new EntityReference(defraimp_imptype.EntityLogicalName, Guid.NewGuid());
            var target = new defraimp_ImporterNotification { Id = this.notificationId, defraimp_imptypeid = existing };
            this.ForPreOperation("Update").WithTarget(target);

            this.Execute();

            Assert.Same(existing, target.defraimp_imptypeid);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAnEmptyCode_StillQueriesByTheEmptyCode()
        {
            // Pins incidental detail: only null is treated as no code, so an empty string is queried.
            this.ForPreOperation("Update").WithTarget(this.Notification(string.Empty));
            var queries = this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName);

            this.Execute();

            var condition = Assert.Single(Assert.Single(queries).GetAllConditions());
            Assert.Equal(string.Empty, Assert.Single(condition.Values));
        }

        [Fact]
        public void Execute_WithSeveralMatchingImpTypes_UsesTheFirstReturned()
        {
            // Pins a suspected defect: the lookup is not ordered or limited, so a duplicated code resolves arbitrarily.
            var first = this.ImpType();
            var target = this.Notification(Code);
            this.ForPreOperation("Create").WithTarget(target);
            this.Runtime.Service.ReturnsRecords(
                defraimp_imptype.EntityLogicalName,
                first,
                new defraimp_imptype { Id = Guid.NewGuid(), defraimp_imptypeId = Guid.NewGuid() });

            this.Execute();

            Assert.Equal(first.Id, target.defraimp_imptypeid.Id);
        }

        [Fact]
        public void Execute_WithALateBoundTarget_SetsTheLookupOnTheTarget()
        {
            // ToEntity shares the Target's attributes, so the lookup is set on a late-bound Target as well.
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, this.notificationId);
            target[defraimp_ImporterNotification.Fields.defraimp_ImpType] = Code;
            this.ForPreOperation("Create").WithTarget(target);
            this.Runtime.Service.ReturnsRecords(defraimp_imptype.EntityLogicalName, this.ImpType());

            this.Execute();

            var lookup = Assert.IsType<EntityReference>(target[defraimp_ImporterNotification.Fields.defraimp_imptypeid]);
            Assert.Equal(this.impTypeId, lookup.Id);
        }

        [Fact]
        public void Execute_WhenTheReadFails_SurfacesTheFailure()
        {
            this.ForPreOperation("Create").WithTarget(this.Notification(Code));
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(new InvalidOperationException("The read failed."));
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<OrganizationRequest>()))
                .Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The read failed.", exception.ToString());
        }

        private PluginRuntime ForPreOperation(string message)
        {
            return this.Runtime.ForStep(message, defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private defraimp_ImporterNotification Notification(string code)
        {
            return new defraimp_ImporterNotification { Id = this.notificationId, defraimp_ImpType = code };
        }

        private defraimp_imptype ImpType()
        {
            return new defraimp_imptype { Id = this.impTypeId, defraimp_imptypeId = this.impTypeId };
        }
    }
}
