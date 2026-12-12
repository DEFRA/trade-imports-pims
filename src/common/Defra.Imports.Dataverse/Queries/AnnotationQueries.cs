namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries over notes (annotations).
    /// </summary>
    public class AnnotationQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="AnnotationQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public AnnotationQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Finds the notes that are regarding a record. The read is neither ordered nor paged, so only the first page
        /// that Dataverse returns is used, in the order that it returns it.
        /// </summary>
        /// <param name="regardingId">The identifier of the record that the notes are regarding.</param>
        /// <returns>The notes, with their identifier, subject, mime type, text and file name only.</returns>
        public IReadOnlyList<Annotation> FindNotesRegarding(Guid regardingId)
        {
            var query =
                from note in this.context.AnnotationSet
                where note.ObjectId.Id == regardingId
                select new Annotation
                {
                    Id = note.Id,
                    Subject = note.Subject,
                    MimeType = note.MimeType,
                    NoteText = note.NoteText,
                    FileName = note.FileName,
                };

            // TODO: the legacy repository read the same columns, although only the subject and text are used. The read
            // is unordered and unpaged, so the notes of a record with more than one page are not all cloned. This is
            // preserved from the legacy plug-in and should be investigated.
            return query.ToList();
        }
    }
}
