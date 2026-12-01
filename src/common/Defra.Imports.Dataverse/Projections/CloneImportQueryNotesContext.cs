namespace Defra.Imports.Dataverse.Projections
{
    using System;

    /// <summary>
    /// The values of an import query that are needed to clone the notes of the query it was cloned from. Use
    /// <see cref="Defra.Imports.Dataverse.Extensions.ImportQueryExtensions.ToCloneNotesContext(Defra.Imports.Dataverse.Model.defraimp_importquery)"/>
    /// to project an import query onto it.
    /// </summary>
    public sealed class CloneImportQueryNotesContext
    {
        /// <summary>Initializes a new instance of the <see cref="CloneImportQueryNotesContext"/> class.</summary>
        /// <param name="importQueryId">The identifier of the import query that the notes are cloned onto.</param>
        /// <param name="originalQueryId">The identifier of the import query that it was cloned from, if it has one.</param>
        public CloneImportQueryNotesContext(Guid importQueryId, Guid? originalQueryId)
        {
            this.ImportQueryId = importQueryId;
            this.OriginalQueryId = originalQueryId;
        }

        /// <summary>Gets the identifier of the import query that the notes are cloned onto.</summary>
        public Guid ImportQueryId { get; }

        /// <summary>Gets the identifier of the import query that this one was cloned from, or null if it has none.</summary>
        public Guid? OriginalQueryId { get; }
    }
}
