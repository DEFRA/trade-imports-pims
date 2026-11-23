namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Xrm.Workflows;
    using Moq;
    using Xunit;

    // The handler checks its dependencies on construction. How it adapts the argument and handles failures is proved
    // through the activity, where the tests run in a workflow host.
    public sealed class RandomRiskAssessmentHandlerTests
    {
        [Fact]
        public void Constructor_NullDependency_ThrowsArgumentNullException()
        {
            var activity = new RandomRiskAssessment();

            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessmentHandler(null, Context(), Assessor(), Log()));
            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessmentHandler(activity, null, Assessor(), Log()));
            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessmentHandler(activity, Context(), null, Log()));
            Assert.Throws<ArgumentNullException>(() => new RandomRiskAssessmentHandler(activity, Context(), Assessor(), null));
        }

        private static CodeActivityContext Context()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }

        private static IRandomRiskAssessor Assessor()
        {
            return new Mock<IRandomRiskAssessor>(MockBehavior.Strict).Object;
        }

        private static ILogWriter Log()
        {
            return new Mock<ILogWriter>(MockBehavior.Strict).Object;
        }
    }
}
