namespace Defra.Imports.UnitTests.Workflows.Autonumber
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.ServiceModel;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // The three autonumber activities take the same argument, read the autonumber by key and write it back with an
    // explicit update. They differ only in the number written, so one set of cases is run through each activity.
    public abstract class AutonumberActivityTests<TActivity> : WorkflowActivityTestBase<TActivity>
        where TActivity : CodeActivity, new()
    {
        private const string CounterInput = "AutonumberCounterName";
        private const string Key = "P1_QUOTA";
        private const int StartingNumber = 5;

        private readonly Guid autonumberId = Guid.NewGuid();
        private readonly IList<Entity> updates = new List<Entity>();

        protected AutonumberActivityTests()
        {
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Callback<Entity>(entity => this.updates.Add(entity));
        }

        // The number that the activity writes when the stored number is five.
        protected abstract int ExpectedNumber { get; }

        [Fact]
        public void Activity_Input_IsARequiredStringArgumentWithItsRegisteredName()
        {
            var property = typeof(TActivity).GetProperty(CounterInput);

            Assert.Equal(typeof(InArgument<string>), property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal("Autonumber Counter Name", property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Null(property.GetCustomAttribute<ReferenceTargetAttribute>());
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheCounterNameInputAndNoOutputs()
        {
            var arguments = typeof(TActivity)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(new[] { CounterInput }, arguments);
            Assert.DoesNotContain(typeof(TActivity).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_ExistingAutonumber_WritesTheNewNumberToThatRecordOnce()
        {
            this.Seed(this.Stored(StartingNumber));

            this.Invoke(CounterInput, Key);

            var update = Assert.Single(this.updates);
            Assert.Equal(defraimp_autonumber.EntityLogicalName, update.LogicalName);
            Assert.Equal(this.autonumberId, update.Id);
            Assert.Equal(this.ExpectedNumber, update.GetAttributeValue<int?>(defraimp_autonumber.Fields.defraimp_CurrentNumber));
        }

        [Fact]
        public void Invoke_ExistingAutonumber_ReadsTheAutonumberTableOnceByKeyThenUpdatesOnce()
        {
            var queries = this.Seed(this.Stored(StartingNumber));

            this.Invoke(CounterInput, Key);

            var query = Assert.Single(queries);
            Assert.Equal(defraimp_autonumber.EntityLogicalName, query.EntityName);
            Assert.True(query.UsesOnlyAndFilters());
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_autonumber.Fields.defraimp_Key, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(Key, Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Contains(defraimp_autonumber.Fields.defraimp_CurrentNumber, query.ColumnSet.Columns);
            this.Runtime.Service.VerifyQueried(defraimp_autonumber.EntityLogicalName, Times.Once());
            this.Runtime.Service.Verify(service => service.Update(It.IsAny<Entity>()), Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Invoke_ExistingAutonumber_UsesTheServiceOfTheExecutingUserAndReturnsNoOutputs()
        {
            this.Seed(this.Stored(StartingNumber));

            var output = this.Invoke(CounterInput, Key);

            Assert.Empty(output);
            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_PluginExceptionFromTheUpdate_IsTracedAsAnErrorAndSwallowed()
        {
            this.Seed(this.Stored(StartingNumber));
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Throws(new InvalidPluginExecutionException("Update refused."));

            this.Invoke(CounterInput, Key);

            Assert.Contains(this.Runtime.Tracing.Messages, message => message.EndsWith(": Error: Update refused.", StringComparison.Ordinal));
        }

        [Fact]
        public void Invoke_PluginExceptionFromTheRead_IsTracedAsAnErrorAndSwallowedWithNoUpdate()
        {
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<OrganizationRequest>()))
                .Throws(new InvalidPluginExecutionException("Read refused."));
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(new InvalidPluginExecutionException("Read refused."));

            this.Invoke(CounterInput, Key);

            Assert.Contains(this.Runtime.Tracing.Messages, message => message.EndsWith(": Error: Read refused.", StringComparison.Ordinal));
            Assert.Empty(this.updates);
        }

        [Fact]
        public void Invoke_OtherServiceFaultFromTheUpdate_IsNotCaughtAndReachesTheCallerUnchanged()
        {
            this.Seed(this.Stored(StartingNumber));
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The service failed.");
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Throws(fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(CounterInput, Key));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, fault));
        }

        [Fact]
        public void Invoke_CounterNameLeftOut_FailsBeforeTheActivityRunsAndCallsNothing()
        {
            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(new Dictionary<string, object>());
        }

        private defraimp_autonumber Stored(int number)
        {
            return new defraimp_autonumber { Id = this.autonumberId, defraimp_Key = Key, defraimp_CurrentNumber = number };
        }

        private IList<QueryExpression> Seed(params Entity[] records)
        {
            return this.Runtime.Service.ReturnsRecords(defraimp_autonumber.EntityLogicalName, records);
        }
    }
}
