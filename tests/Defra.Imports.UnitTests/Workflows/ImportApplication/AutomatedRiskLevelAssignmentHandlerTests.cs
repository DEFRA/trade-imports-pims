namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Workflows.ImportApplication;
    using Moq;
    using Xunit;

    // The handler checks its dependencies on construction. How it adapts the argument is proved through the activity,
    // where the tests run in a workflow host.
    public sealed class AutomatedRiskLevelAssignmentHandlerTests
    {
        [Fact]
        public void Constructor_NullDependency_ThrowsArgumentNullException()
        {
            var activity = new AutomatedRiskLevelAssignment();

            Assert.Throws<ArgumentNullException>(() => new AutomatedRiskLevelAssignmentHandler(null, Context(), Assigner()));
            Assert.Throws<ArgumentNullException>(() => new AutomatedRiskLevelAssignmentHandler(activity, null, Assigner()));
            Assert.Throws<ArgumentNullException>(() => new AutomatedRiskLevelAssignmentHandler(activity, Context(), null));
        }

        private static CodeActivityContext Context()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }

        private static IAutomatedRiskLevelAssigner Assigner()
        {
            return new Mock<IAutomatedRiskLevelAssigner>(MockBehavior.Strict).Object;
        }
    }
}
