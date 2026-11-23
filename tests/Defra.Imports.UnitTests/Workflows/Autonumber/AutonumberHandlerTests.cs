namespace Defra.Imports.UnitTests.Workflows.Autonumber
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Workflows;
    using Defra.Imports.Workflows.Autonumber;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The handlers check their dependencies on construction. How they adapt the argument and handle failures is
    // proved through the activities, where the tests run in a workflow host.
    public sealed class AutonumberHandlerTests
    {
        [Fact]
        public void IncrementHandler_NullDependency_ThrowsArgumentNullException()
        {
            var activity = new IncrementAutonumber();

            Assert.Throws<ArgumentNullException>(() => new IncrementAutonumberHandler(null, Context(), Counters(), Log()));
            Assert.Throws<ArgumentNullException>(() => new IncrementAutonumberHandler(activity, null, Counters(), Log()));
            Assert.Throws<ArgumentNullException>(() => new IncrementAutonumberHandler(activity, Context(), null, Log()));
            Assert.Throws<ArgumentNullException>(() => new IncrementAutonumberHandler(activity, Context(), Counters(), null));
        }

        [Fact]
        public void DecrementHandler_NullDependency_ThrowsArgumentNullException()
        {
            var activity = new DecrementAutonumber();

            Assert.Throws<ArgumentNullException>(() => new DecrementAutonumberHandler(null, Context(), Counters(), Log()));
            Assert.Throws<ArgumentNullException>(() => new DecrementAutonumberHandler(activity, null, Counters(), Log()));
            Assert.Throws<ArgumentNullException>(() => new DecrementAutonumberHandler(activity, Context(), null, Log()));
            Assert.Throws<ArgumentNullException>(() => new DecrementAutonumberHandler(activity, Context(), Counters(), null));
        }

        [Fact]
        public void ResetHandler_NullDependency_ThrowsArgumentNullException()
        {
            var activity = new ResetAutonumber();

            Assert.Throws<ArgumentNullException>(() => new ResetAutonumberHandler(null, Context(), Counters(), Log()));
            Assert.Throws<ArgumentNullException>(() => new ResetAutonumberHandler(activity, null, Counters(), Log()));
            Assert.Throws<ArgumentNullException>(() => new ResetAutonumberHandler(activity, Context(), null, Log()));
            Assert.Throws<ArgumentNullException>(() => new ResetAutonumberHandler(activity, Context(), Counters(), null));
        }

        private static CodeActivityContext Context()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }

        private static AutonumberCounters Counters()
        {
            var service = new Mock<IOrganizationService>(MockBehavior.Strict).Object;
            return new AutonumberCounters(new AutonumberQueries(new ImportsContext(service)), service);
        }

        private static ILogWriter Log()
        {
            return new Mock<ILogWriter>(MockBehavior.Strict).Object;
        }
    }
}
