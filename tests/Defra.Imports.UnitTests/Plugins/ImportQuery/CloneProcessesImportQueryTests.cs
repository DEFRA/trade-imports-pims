namespace Defra.Imports.UnitTests.Plugins.ImportQuery
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImportQuery;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    // Characterises CloneProcessesImportQuery through the plug-in, so that the same tests run before and after its
    // migration. The legacy plug-in saves the notes through ImportsContext.SaveChanges, which sends one
    // Execute(CreateRequest) per note, so the creations are recorded in that shape.
    public sealed class CloneProcessesImportQueryTests : PluginTestBase<CloneProcessesImportQuery>
    {
        private readonly Guid cloneId = Guid.NewGuid();
        private readonly Guid originalId = Guid.NewGuid();
        private readonly List<Entity> created = new List<Entity>();

        [Fact]
        public void Execute_WithAnOriginalQuery_ReadsTheNotesOfTheOriginalQueryByRegardingIdentifier()
        {
            var queries = this.Arrange(this.Clone(), this.Note("Subject", "Text"));

            this.Execute();

            var query = Assert.Single(queries);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(Annotation.Fields.ObjectId, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(this.originalId, Assert.Single(condition.Values));
        }

        [Fact]
        public void Execute_WithNotes_CreatesOneNoteOnTheCloneForEachNoteOfTheOriginal()
        {
            this.Arrange(this.Clone(), this.Note("First", "One"), this.Note("Second", "Two"));

            this.Execute();

            Assert.Equal(2, this.created.Count);
            Assert.All(this.created, note =>
            {
                Assert.Equal(Annotation.EntityLogicalName, note.LogicalName);
                Assert.Equal(defraimp_importquery.EntityLogicalName, note.GetAttributeValue<EntityReference>(Annotation.Fields.ObjectId).LogicalName);
                Assert.Equal(this.cloneId, note.GetAttributeValue<EntityReference>(Annotation.Fields.ObjectId).Id);
                Assert.Equal(defraimp_importquery.EntityLogicalName, note.GetAttributeValue<string>(Annotation.Fields.ObjectTypeCode));
            });
            Assert.Equal(new[] { "First", "Second" }, this.created.Select(note => note.GetAttributeValue<string>(Annotation.Fields.Subject)));
            Assert.Equal(new[] { "One", "Two" }, this.created.Select(note => note.GetAttributeValue<string>(Annotation.Fields.NoteText)));
        }

        [Fact]
        public void Execute_WithNotes_ReadsOnceThenCreatesEachNote()
        {
            this.Arrange(this.Clone(), this.Note("First", "One"), this.Note("Second", "Two"));

            this.Execute();

            this.Runtime.Service.VerifyQueried(Annotation.EntityLogicalName, Times.Once());
            Assert.Equal(2, this.Runtime.Service.Invocations.Count(call => call.Method.Name == nameof(IOrganizationService.Execute) && call.Arguments[0] is CreateRequest));
            Assert.Equal(typeof(RetrieveMultipleRequest), this.Runtime.Service.Invocations.First().Arguments[0].GetType());
        }

        [Fact]
        public void Execute_WithNotes_ChangesNothingOnTheTarget()
        {
            var target = this.Clone();
            var original = target[defraimp_importquery.Fields.defraimp_OriginalQuery];
            var keys = target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            this.Arrange(target, this.Note("Subject", "Text"));

            this.Execute();

            Assert.Equal(keys, target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Same(original, target[defraimp_importquery.Fields.defraimp_OriginalQuery]);
        }

        [Fact]
        public void Execute_WithNotes_WritesOnlyTheRegardingRecordTypeSubjectAndText()
        {
            // The mime type and file name of the original note are read but not copied.
            var original = this.Note("Subject", "Text");
            original.MimeType = "text/plain";
            original.FileName = "file.txt";
            this.Arrange(this.Clone(), original);

            this.Execute();

            var note = Assert.Single(this.created);
            Assert.Equal(
                new[] { Annotation.Fields.NoteText, Annotation.Fields.ObjectId, Annotation.Fields.ObjectTypeCode, Annotation.Fields.Subject },
                note.Attributes.Keys.Where(key => key != Annotation.Fields.AnnotationId).OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void Execute_WithPaddedSubjectAndText_TrimsTheSubjectButNotTheText()
        {
            this.Arrange(this.Clone(), this.Note("  Subject  ", "  Text  "));

            this.Execute();

            var note = Assert.Single(this.created);
            Assert.Equal("Subject", note.GetAttributeValue<string>(Annotation.Fields.Subject));
            Assert.Equal("  Text  ", note.GetAttributeValue<string>(Annotation.Fields.NoteText));
        }

        [Fact]
        public void Execute_WithANoteWithoutSubjectOrText_CreatesTheNoteWithEmptyStrings()
        {
            this.Arrange(this.Clone(), new Annotation { Id = Guid.NewGuid() });

            this.Execute();

            var note = Assert.Single(this.created);
            Assert.Equal(string.Empty, note.GetAttributeValue<string>(Annotation.Fields.Subject));
            Assert.Equal(string.Empty, note.GetAttributeValue<string>(Annotation.Fields.NoteText));
        }

        [Fact]
        public void Execute_WithNoNotesOnTheOriginal_ReadsOnceAndWritesNothing()
        {
            this.Arrange(this.Clone());

            this.Execute();

            Assert.Empty(this.created);
            this.Runtime.Service.VerifyQueried(Annotation.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithNoOriginalQuery_ReadsAndWritesNothing()
        {
            this.Arrange(new defraimp_importquery { Id = this.cloneId });

            this.Execute();

            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithALateBoundTarget_ClonesTheNotes()
        {
            var target = new Entity(defraimp_importquery.EntityLogicalName, this.cloneId);
            target[defraimp_importquery.Fields.defraimp_OriginalQuery] = new EntityReference(defraimp_importquery.EntityLogicalName, this.originalId);
            this.Arrange(target, this.Note("Subject", "Text"));

            this.Execute();

            var note = Assert.Single(this.created);
            Assert.Equal(this.cloneId, note.GetAttributeValue<EntityReference>(Annotation.Fields.ObjectId).Id);
        }

        [Fact]
        public void Execute_WhenTheReadFails_SurfacesTheFailureAndWritesNothing()
        {
            this.Arrange(this.Clone());
            this.Runtime.Service.Reset();
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(new InvalidOperationException("The read failed."));
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<OrganizationRequest>()))
                .Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The read failed.", exception.ToString());
            Assert.Empty(this.created);
        }

        [Fact]
        public void Execute_WhenACreationFails_SurfacesTheFailure()
        {
            this.Arrange(this.Clone(), this.Note("Subject", "Text"));
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<CreateRequest>()))
                .Throws(new InvalidOperationException("The creation failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The creation failed.", exception.ToString());
        }

        // Suspected defect, pinned so that it can be deleted deliberately when it is fixed: an original query attribute
        // that is present but null is not treated as absent, so the plug-in fails with a null reference.
        [Fact]
        public void Execute_WithANullOriginalQuery_FailsWithoutCallingTheService()
        {
            var target = new defraimp_importquery { Id = this.cloneId };
            target[defraimp_importquery.Fields.defraimp_OriginalQuery] = null;
            this.Arrange(target);

            Assert.ThrowsAny<Exception>(this.Execute);

            this.Runtime.Service.VerifyNoOtherCalls();
        }

        private defraimp_importquery Clone()
        {
            return new defraimp_importquery
            {
                Id = this.cloneId,
                defraimp_OriginalQuery = new EntityReference(defraimp_importquery.EntityLogicalName, this.originalId),
            };
        }

        private Annotation Note(string subject, string text)
        {
            return new Annotation { Id = Guid.NewGuid(), Subject = subject, NoteText = text };
        }

        private IList<QueryExpression> Arrange(Entity target, params Entity[] notes)
        {
            this.Runtime
                .ForStep("Create", defraimp_importquery.EntityLogicalName, PluginStages.PostOperation, PluginModes.Synchronous)
                .WithTarget(target);
            var queries = this.Runtime.Service.ReturnsRecords(Annotation.EntityLogicalName, notes);
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<CreateRequest>()))
                .Callback<OrganizationRequest>(request => this.created.Add(((CreateRequest)request).Target))
                .Returns(new CreateResponse { Results = new ParameterCollection { { "id", Guid.NewGuid() } } });
            return queries;
        }
    }
}
