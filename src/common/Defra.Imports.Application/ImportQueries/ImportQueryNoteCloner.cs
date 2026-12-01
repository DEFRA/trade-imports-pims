namespace Defra.Imports.Application.ImportQueries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class ImportQueryNoteCloner : IImportQueryNoteCloner
    {
        private readonly AnnotationQueries queries;
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="ImportQueryNoteCloner"/> class.</summary>
        /// <param name="queries">The Dataverse queries used to read the notes of the original query.</param>
        /// <param name="context">
        /// The invocation-local context that saves the new notes. It is separate from the one that the queries use, and
        /// acts as the executing user.
        /// </param>
        public ImportQueryNoteCloner(AnnotationQueries queries, ImportsContext context)
        {
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <inheritdoc/>
        public void CloneNotes(CloneImportQueryNotesContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.OriginalQueryId == null)
            {
                return;
            }

            var notes = this.queries.FindNotesRegarding(context.OriginalQueryId.Value);
            if (!notes.Any())
            {
                return;
            }

            foreach (var note in notes)
            {
                // The mime type and file name are read but not copied, and no attachment is read, so a note with an
                // attachment is cloned without it. This is preserved from the legacy plug-in and should be investigated.
                this.context.AddObject(new Annotation
                {
                    ObjectId = new EntityReference(defraimp_importquery.EntityLogicalName, context.ImportQueryId),
                    ObjectTypeCode = defraimp_importquery.EntityLogicalName,
                    Subject = note.Subject?.Trim() ?? string.Empty,
                    NoteText = note.NoteText ?? string.Empty,
                });
            }

            // SaveChanges creates the notes one at a time, and stops at the first failure. Each is a separate create
            // inside the surrounding plug-in transaction.
            this.context.SaveChanges();
        }
    }
}
