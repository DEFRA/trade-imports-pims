namespace Defra.Imports.Application.FieldMapping
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Copies fields from one record to another according to a mapping file, and updates the record that receives them.
    /// </summary>
    public interface IRecordFieldMapper
    {
        /// <summary>
        /// Reads the mapping file from a web resource and copies the mapped fields. Nothing is read or written beyond the
        /// web resource if it holds no content. The target record is updated explicitly, once, if the file maps any
        /// field.
        /// </summary>
        /// <param name="source">The record to copy from.</param>
        /// <param name="target">The record to copy to, which is updated.</param>
        /// <param name="mappingWebResource">The web resource that holds the mapping file.</param>
        /// <param name="overwriteExisting">Whether a value that the target already holds is replaced.</param>
        void MapUsingWebResource(EntityReference source, EntityReference target, EntityReference mappingWebResource, bool overwriteExisting);

        /// <summary>
        /// Copies the fields that a mapping file names. Nothing is read or written if the text is null or empty or maps
        /// no field. The target record is updated explicitly, once, otherwise.
        /// </summary>
        /// <param name="source">The record to copy from.</param>
        /// <param name="target">The record to copy to, which is updated.</param>
        /// <param name="mappingXml">The text of the mapping file.</param>
        /// <param name="overwriteExisting">Whether a value that the target already holds is replaced.</param>
        void MapUsingXml(EntityReference source, EntityReference target, string mappingXml, bool overwriteExisting);
    }
}
