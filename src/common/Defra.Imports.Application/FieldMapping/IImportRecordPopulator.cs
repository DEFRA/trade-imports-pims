namespace Defra.Imports.Application.FieldMapping
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Copies fields to an import record from the ITAHC or the importer notification of a match record, using the
    /// sections of a mapping file that the match record chooses. The import record is updated explicitly, once, if the
    /// mapping names any field.
    /// </summary>
    public interface IImportRecordPopulator
    {
        /// <summary>Copies the sections that the match record says to take from the ITAHC.</summary>
        /// <param name="matchRecord">The match record that holds the copy flags.</param>
        /// <param name="itahc">The ITAHC to copy from.</param>
        /// <param name="importRecord">The import record to copy to, which is updated.</param>
        /// <param name="mappingWebResource">The web resource that holds the mapping file.</param>
        /// <param name="overwriteExisting">Whether a value that the import record already holds is replaced.</param>
        void PopulateFromItahc(EntityReference matchRecord, EntityReference itahc, EntityReference importRecord, EntityReference mappingWebResource, bool overwriteExisting);

        /// <summary>Copies the sections that the match record says to take from the importer notification.</summary>
        /// <param name="matchRecord">The match record that holds the copy flags.</param>
        /// <param name="importerNotification">The importer notification to copy from.</param>
        /// <param name="importRecord">The import record to copy to, which is updated.</param>
        /// <param name="mappingWebResource">The web resource that holds the mapping file.</param>
        /// <param name="overwriteExisting">Whether a value that the import record already holds is replaced.</param>
        void PopulateFromImporterNotification(EntityReference matchRecord, EntityReference importerNotification, EntityReference importRecord, EntityReference mappingWebResource, bool overwriteExisting);
    }
}
