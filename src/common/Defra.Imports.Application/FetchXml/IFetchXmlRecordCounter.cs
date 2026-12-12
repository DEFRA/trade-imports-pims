namespace Defra.Imports.Application.FetchXml
{
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Counts the records that match FetchXML conditions. It only reads; it never writes.
    /// </summary>
    public interface IFetchXmlRecordCounter
    {
        /// <summary>
        /// Builds an aggregate fetch that counts the records of the table that match the conditions and link
        /// entities, completes any <c>{{attribute}}</c> placeholders in it from the primary record, runs it, and
        /// returns the count from the first row.
        /// </summary>
        /// <param name="entitySchemaName">The schema name of the table to count.</param>
        /// <param name="fetchXmlConditions">The FetchXML conditions, placed inside the filter. They are not validated.</param>
        /// <param name="fetchXmlLinkEntities">The FetchXML link entities, placed after the filter. It may be null.</param>
        /// <param name="primaryEntity">The record that supplies the placeholder values.</param>
        /// <returns>The count.</returns>
        int Count(string entitySchemaName, string fetchXmlConditions, string fetchXmlLinkEntities, EntityReference primaryEntity);
    }
}
