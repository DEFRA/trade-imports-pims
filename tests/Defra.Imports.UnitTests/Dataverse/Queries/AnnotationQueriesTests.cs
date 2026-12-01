namespace Defra.Imports.UnitTests.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Client;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    public sealed class AnnotationQueriesTests
    {
        private readonly Guid regardingId = Guid.NewGuid();
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;
        private readonly AnnotationQueries queries;

        public AnnotationQueriesTests()
        {
            this.context = new ImportsContext(this.service.Object);
            this.queries = new AnnotationQueries(this.context);
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new AnnotationQueries(null));
        }

        [Fact]
        public void Constructor_Context_StopsTrackingBecauseTheQueriesAreReadOnly()
        {
            Assert.Equal(MergeOption.NoTracking, this.context.MergeOption);
        }

        [Fact]
        public void FindNotesRegarding_MatchingNotes_ReturnsThemInTheOrderRead()
        {
            this.service.ReturnsRecords(
                Annotation.EntityLogicalName,
                new Annotation { Id = Guid.NewGuid(), Subject = "First", NoteText = "One" },
                new Annotation { Id = Guid.NewGuid(), Subject = "Second", NoteText = "Two" });

            var notes = this.queries.FindNotesRegarding(this.regardingId);

            Assert.Equal(new[] { "First", "Second" }, notes.Select(note => note.Subject));
            Assert.Equal(new[] { "One", "Two" }, notes.Select(note => note.NoteText));
        }

        [Fact]
        public void FindNotesRegarding_NoMatchingNotes_ReturnsAnEmptyList()
        {
            this.service.ReturnsRecords(Annotation.EntityLogicalName);

            Assert.Empty(this.queries.FindNotesRegarding(this.regardingId));
        }

        [Fact]
        public void FindNotesRegarding_Record_QueriesTheNotesByRegardingIdentifierForTheirSubjectTextMimeTypeAndFileName()
        {
            var recorded = this.service.ReturnsRecords(Annotation.EntityLogicalName, new Annotation { Id = Guid.NewGuid() });

            this.queries.FindNotesRegarding(this.regardingId);

            var query = Assert.Single(recorded);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(Annotation.Fields.ObjectId, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(this.regardingId, Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Equal(
                new[]
                {
                    Annotation.Fields.FileName,
                    Annotation.Fields.MimeType,
                    Annotation.Fields.NoteText,
                    Annotation.Fields.Subject,
                },
                query.ColumnSet.Columns.OrderBy(column => column, StringComparer.Ordinal));
        }
    }
}
