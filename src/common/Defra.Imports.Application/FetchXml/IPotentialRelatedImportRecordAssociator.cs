namespace Defra.Imports.Application.FetchXml
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Associates a record with the import applications whose primary ITAHC or primary importer notification is the
    /// one given.
    /// </summary>
    public interface IPotentialRelatedImportRecordAssociator
    {
        /// <summary>
        /// Finds the import applications whose primary ITAHC is the given ITAHC or whose primary importer
        /// notification is the given importer notification, then, if any were found, issues one explicit
        /// <c>Associate</c> of them with the primary record through the potentially related import records
        /// relationship. Nothing is written when none was found.
        /// </summary>
        /// <param name="primaryEntity">The record to associate the import applications with.</param>
        /// <param name="itahc">The ITAHC. It must not be null.</param>
        /// <param name="importerNotification">The importer notification. It must not be null.</param>
        void Associate(EntityReference primaryEntity, EntityReference itahc, EntityReference importerNotification);
    }
}
