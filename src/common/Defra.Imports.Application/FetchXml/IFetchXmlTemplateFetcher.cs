namespace Defra.Imports.Application.FetchXml
{
    using System.Collections.Generic;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Completes a FetchXML template with values from a primary record, then runs it. It only reads; it never writes.
    /// </summary>
    public interface IFetchXmlTemplateFetcher
    {
        /// <summary>
        /// Replaces each <c>{{attribute}}</c> placeholder in the template with the value of that attribute on the
        /// primary record, which is read once, with one column for each placeholder, and only if the template has a
        /// placeholder. It then runs the completed FetchXML and returns the records found.
        /// </summary>
        /// <param name="template">The FetchXML template. It must not be null or empty.</param>
        /// <param name="primaryEntity">The record that supplies the placeholder values. It must not be null.</param>
        /// <returns>The records that the completed FetchXML returned, in the order returned.</returns>
        IReadOnlyList<Entity> Fetch(string template, EntityReference primaryEntity);
    }
}
