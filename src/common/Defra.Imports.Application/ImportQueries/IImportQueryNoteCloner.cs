namespace Defra.Imports.Application.ImportQueries
{
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Copies the notes of the import query that an import query was cloned from.
    /// </summary>
    public interface IImportQueryNoteCloner
    {
        /// <summary>
        /// Reads the notes of the original query and creates a copy of each on the import query, saving them in one
        /// call that creates each in turn. It writes nothing if there is no original query or it has no notes.
        /// </summary>
        /// <param name="context">The identifiers of the import query and of its original query.</param>
        void CloneNotes(CloneImportQueryNotesContext context);
    }
}
