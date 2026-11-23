namespace Defra.Imports.Application.FieldMapping
{
    using System.Collections.Generic;
    using System.Xml;

    /// <summary>
    /// Reads a mapping file into a map from the attribute to copy from to the attribute to copy to. The text must be
    /// in the following format.
    /// <code>
    /// &lt;FieldMappings&gt;
    ///   &lt;FieldMapping mapfrom="defraimp_name" mapto="defraimp_title" /&gt;
    ///   &lt;FieldMapping mapfrom="defraimp_organisation" mapto="defraimp_account" /&gt;
    /// &lt;/FieldMappings&gt;
    /// </code>
    /// </summary>
    public sealed class FieldMappingConfigParser
    {
        /// <summary>Parses the text of a mapping file.</summary>
        /// <param name="configContents">The text of the mapping file.</param>
        /// <returns>The attribute to copy from, with the attribute to copy to, for each mapping, in file order.</returns>
        public Dictionary<string, string> ParseMappingConfig(string configContents)
        {
            // TODO: the legacy parser meant to validate the file against a schema and never did. A file that is not well
            // formed fails with an XmlException, a mapping with no mapfrom or mapto attribute fails with a null
            // reference, and a source attribute that is mapped twice fails with an ArgumentException. All are preserved
            // and should be investigated.
            var outputMap = new Dictionary<string, string>();

            var xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(configContents);
            var fieldMappingNodes = xmlDoc.GetElementsByTagName("FieldMapping");

            foreach (XmlNode fieldMappingNode in fieldMappingNodes)
            {
                if (fieldMappingNode.Attributes != null)
                {
                    var mapFromField = fieldMappingNode.Attributes["mapfrom"].Value;
                    var mapToField = fieldMappingNode.Attributes["mapto"].Value;

                    if (mapFromField != null && mapToField != null)
                    {
                        outputMap.Add(mapFromField, mapToField);
                    }
                }
            }

            return outputMap;
        }
    }
}
