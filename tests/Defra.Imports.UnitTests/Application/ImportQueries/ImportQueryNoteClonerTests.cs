namespace Defra.Imports.UnitTests.Application.ImportQueries
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Application.ImportQueries;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Moq;
    using Xunit;

    public sealed class ImportQueryNoteClonerTests
    {
        private readonly Guid cloneId = Guid.NewGuid();
        private readonly Guid originalId = Guid.NewGuid();
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly List<Entity> created = new List<Entity>();
        private readonly ImportQueryNoteCloner cloner;

        public ImportQueryNoteClonerTests()
        {
            this.cloner = new ImportQueryNoteCloner(
                new AnnotationQueries(new ImportsContext(this.service.Object)),
                new ImportsContext(this.service.Object));
            this.service
                .Setup(value => value.Execute(It.IsAny<CreateRequest>()))
                .Callback<OrganizationRequest>(request => this.created.Add(((CreateRequest)request).Target))
                .Returns(new CreateResponse { Results = new ParameterCollection { { "id", Guid.NewGuid() } } });
        }

        [Fact]
        public void Constructor_NullQueries_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImportQueryNoteCloner(null, new ImportsContext(this.service.Object)));
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImportQueryNoteCloner(new AnnotationQueries(new ImportsContext(this.service.Object)), null));
        }

        [Fact]
        public void CloneNotes_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => this.cloner.CloneNotes(null));
        }

        [Fact]
        public void CloneNotes_NoOriginalQuery_ReadsAndWritesNothing()
        {
            this.cloner.CloneNotes(new CloneImportQueryNotesContext(this.cloneId, null));

            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void CloneNotes_NoteWithNullSubjectAndText_CreatesTheNoteWithEmptyStrings()
        {
            this.service.ReturnsRecords(Annotation.EntityLogicalName, new Annotation { Id = Guid.NewGuid() });

            this.cloner.CloneNotes(new CloneImportQueryNotesContext(this.cloneId, this.originalId));

            var note = Assert.Single(this.created);
            Assert.Equal(string.Empty, note.GetAttributeValue<string>(Annotation.Fields.Subject));
            Assert.Equal(string.Empty, note.GetAttributeValue<string>(Annotation.Fields.NoteText));
        }

        [Fact]
        public void CloneNotes_NotesOfTheOriginal_CreatesThemOnTheCloneWithATrimmedSubject()
        {
            this.service.ReturnsRecords(
                Annotation.EntityLogicalName,
                new Annotation { Id = Guid.NewGuid(), Subject = " First ", NoteText = " One " },
                new Annotation { Id = Guid.NewGuid(), Subject = "Second", NoteText = "Two" });

            this.cloner.CloneNotes(new CloneImportQueryNotesContext(this.cloneId, this.originalId));

            Assert.Equal(new[] { "First", "Second" }, this.created.Select(note => note.GetAttributeValue<string>(Annotation.Fields.Subject)));
            Assert.Equal(new[] { " One ", "Two" }, this.created.Select(note => note.GetAttributeValue<string>(Annotation.Fields.NoteText)));
            Assert.All(this.created, note =>
            {
                var regarding = note.GetAttributeValue<EntityReference>(Annotation.Fields.ObjectId);
                Assert.Equal(defraimp_importquery.EntityLogicalName, regarding.LogicalName);
                Assert.Equal(this.cloneId, regarding.Id);
                Assert.Equal(defraimp_importquery.EntityLogicalName, note.GetAttributeValue<string>(Annotation.Fields.ObjectTypeCode));
            });
        }

        [Fact]
        public void CloneNotes_NoNotes_CreatesNothing()
        {
            this.service.ReturnsRecords(Annotation.EntityLogicalName);

            this.cloner.CloneNotes(new CloneImportQueryNotesContext(this.cloneId, this.originalId));

            Assert.Empty(this.created);
        }
    }
}
