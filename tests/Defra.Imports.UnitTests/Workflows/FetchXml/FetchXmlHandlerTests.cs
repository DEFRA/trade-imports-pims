namespace Defra.Imports.UnitTests.Workflows.FetchXml
{
    using System;
    using System.Activities;
    using System.Runtime.Serialization;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Workflows.MatchRecord;
    using Defra.Imports.Workflows.Utils;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // The handlers only adapt arguments, so what they read and pass on is proved through the activities. These cases
    // check the constructor contract that the activities cannot reach.
    public sealed class FetchXmlHandlerTests
    {
        [Fact]
        public void CountHandler_NullActivity_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountRecordsByFetchXmlHandler(null, UninitialisedContext(), Mock.Of<IWorkflowContext>(), Mock.Of<IFetchXmlRecordCounter>()));
        }

        [Fact]
        public void CountHandler_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountRecordsByFetchXmlHandler(new CountRecordsByFetchXml(), null, Mock.Of<IWorkflowContext>(), Mock.Of<IFetchXmlRecordCounter>()));
        }

        [Fact]
        public void CountHandler_NullWorkflowContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountRecordsByFetchXmlHandler(new CountRecordsByFetchXml(), UninitialisedContext(), null, Mock.Of<IFetchXmlRecordCounter>()));
        }

        [Fact]
        public void CountHandler_NullCounter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountRecordsByFetchXmlHandler(new CountRecordsByFetchXml(), UninitialisedContext(), Mock.Of<IWorkflowContext>(), null));
        }

        [Fact]
        public void SearchHandler_NullActivity_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordSearchHandler(null, UninitialisedContext(), Mock.Of<IWorkflowContext>(), Mock.Of<IPotentialRelatedImportRecordAssociator>()));
        }

        [Fact]
        public void SearchHandler_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordSearchHandler(new PotentialRelatedImportRecordSearch(), null, Mock.Of<IWorkflowContext>(), Mock.Of<IPotentialRelatedImportRecordAssociator>()));
        }

        [Fact]
        public void SearchHandler_NullWorkflowContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordSearchHandler(new PotentialRelatedImportRecordSearch(), UninitialisedContext(), null, Mock.Of<IPotentialRelatedImportRecordAssociator>()));
        }

        [Fact]
        public void SearchHandler_NullAssociator_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PotentialRelatedImportRecordSearchHandler(new PotentialRelatedImportRecordSearch(), UninitialisedContext(), Mock.Of<IWorkflowContext>(), null));
        }

        private static CodeActivityContext UninitialisedContext()
        {
            return (CodeActivityContext)FormatterServices.GetUninitializedObject(typeof(CodeActivityContext));
        }
    }
}
