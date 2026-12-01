namespace Defra.Imports.Dataverse.Extensions
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Extensions for the import query entity.
    /// </summary>
    public static class ImportQueryExtensions
    {
        /// <summary>
        /// Projects an import query onto the values needed to clone the notes of its original query. The import query
        /// is not modified. An import query without an original query attribute is projected with no original query.
        /// </summary>
        /// <param name="importQuery">The import query.</param>
        /// <returns>The context holding the identifiers of the import query and of its original query, if any.</returns>
        public static CloneImportQueryNotesContext ToCloneNotesContext(this defraimp_importquery importQuery)
        {
            if (importQuery == null)
            {
                throw new ArgumentNullException(nameof(importQuery));
            }

            // TODO: the legacy plug-in tested only whether the attribute was present, so an attribute that is present
            // but null fails with a null reference here, as it did there. This is preserved and should be investigated.
            var originalQueryId = importQuery.Contains(defraimp_importquery.Fields.defraimp_OriginalQuery)
                ? importQuery.defraimp_OriginalQuery.Id
                : (Guid?)null;

            return new CloneImportQueryNotesContext(importQuery.Id, originalQueryId);
        }
    }
}
