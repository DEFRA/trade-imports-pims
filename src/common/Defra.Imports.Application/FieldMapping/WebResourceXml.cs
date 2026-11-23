namespace Defra.Imports.Application.FieldMapping
{
    using System;
    using System.Text;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Reads the text of an XML web resource, whose content Dataverse holds as base 64.
    /// </summary>
    public static class WebResourceXml
    {
        private const string ContentColumn = "content";

        /// <summary>
        /// Retrieves a web resource and decodes its content as UTF-8, without any byte order mark. A web resource that
        /// holds no content gives an empty string.
        /// </summary>
        /// <param name="service">The organisation service used to retrieve the web resource.</param>
        /// <param name="webResource">The web resource.</param>
        /// <returns>The text of the web resource.</returns>
        public static string Read(IOrganizationService service, EntityReference webResource)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            if (webResource == null)
            {
                throw new ArgumentNullException(nameof(webResource));
            }

            var webResourceContent = string.Empty;
            var mappingWebResource = service.Retrieve(webResource.LogicalName, webResource.Id, new ColumnSet(ContentColumn));

            if (mappingWebResource.Attributes.Contains(ContentColumn))
            {
                // TODO: content that is not valid base 64 fails with a FormatException. This is preserved from the legacy
                // logic and should be investigated.
                var webResourceBytes = Convert.FromBase64String(mappingWebResource.Attributes[ContentColumn].ToString());
                webResourceContent = Encoding.UTF8.GetString(webResourceBytes);
                var byteOrderMarkUtf8 = Encoding.UTF8.GetString(Encoding.UTF8.GetPreamble());
                if (webResourceContent.StartsWith(byteOrderMarkUtf8, StringComparison.Ordinal))
                {
                    webResourceContent = webResourceContent.Remove(0, byteOrderMarkUtf8.Length);
                }
            }

            return webResourceContent;
        }
    }
}
