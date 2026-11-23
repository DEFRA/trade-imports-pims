namespace Defra.Imports.Application.FieldMapping
{
    using System;
    using System.Collections.Generic;
    using System.Xml;
    using Defra.Imports.Dataverse.Model;

    /// <summary>
    /// Builds the mapping file for copying fields to an import record from the ITAHC or the importer notification of a
    /// match record. The file that is read holds a <c>Generic</c> section, which is always used, and a section for each
    /// of six kinds of detail. The match record holds, for each of those six, a flag that says which of the two records
    /// the detail is copied from, <see langword="true"/> for the ITAHC and <see langword="false"/> for the importer
    /// notification.
    /// </summary>
    public static class MatchMappingXml
    {
        private const string GenericSection = "Generic";

        /// <summary>Builds the mapping file for copying from the ITAHC.</summary>
        /// <param name="matchRecord">The match record, which holds the copy flags.</param>
        /// <param name="mappingXml">The text of the mapping file that holds every section.</param>
        /// <returns>The text of the mapping file for the sections whose flag is <see langword="true"/>.</returns>
        public static string ForItahc(defraimp_matchrecord matchRecord, string mappingXml)
        {
            return Generate(matchRecord, mappingXml, true);
        }

        /// <summary>Builds the mapping file for copying from the importer notification.</summary>
        /// <param name="matchRecord">The match record, which holds the copy flags.</param>
        /// <param name="mappingXml">The text of the mapping file that holds every section.</param>
        /// <returns>The text of the mapping file for the sections whose flag is <see langword="false"/>.</returns>
        public static string ForImporterNotification(defraimp_matchrecord matchRecord, string mappingXml)
        {
            return Generate(matchRecord, mappingXml, false);
        }

        private static string Generate(defraimp_matchrecord matchRecord, string mappingXml, bool flagValueForSource)
        {
            if (matchRecord == null)
            {
                throw new ArgumentNullException(nameof(matchRecord));
            }

            var fieldsToMap = GetNodeValues(matchRecord, mappingXml, flagValueForSource);

            var xmlDocument = new XmlDocument();

            var element = xmlDocument.CreateNode(XmlNodeType.Element, "FieldMappings", "FieldMappings");

            foreach (var field in fieldsToMap)
            {
                var xmlLine = new XmlDocument();
                xmlLine.LoadXml(field);
                var node = xmlLine.DocumentElement;
                var importNode = xmlDocument.ImportNode(node, true);
                element.AppendChild(importNode);
            }

            xmlDocument.AppendChild(element);

            return xmlDocument.OuterXml;
        }

        private static List<string> GetNodeValues(defraimp_matchrecord matchRecord, string mappingXml, bool flagValueForSource)
        {
            var fieldsToMap = new List<string>();

            // A flag that is not set is neither true nor false, so none of its section is copied from either record.
            fieldsToMap.AddRange(ParseMappingConfig(GenericSection, mappingXml));

            if (matchRecord.defraimp_CopyConsignorFrom == flagValueForSource)
            {
                fieldsToMap.AddRange(ParseMappingConfig("Consignor", mappingXml));
            }

            if (matchRecord.defraimp_CopyConsigneeFrom == flagValueForSource)
            {
                fieldsToMap.AddRange(ParseMappingConfig("Consignee", mappingXml));
            }

            if (matchRecord.defraimp_CopyPlaceofDestinationFrom == flagValueForSource)
            {
                fieldsToMap.AddRange(ParseMappingConfig("PlaceOfDestination", mappingXml));
            }

            if (matchRecord.defraimp_CopyPlaceofOriginFrom == flagValueForSource)
            {
                fieldsToMap.AddRange(ParseMappingConfig("PlaceOfOrigin", mappingXml));
            }

            if (matchRecord.defraimp_CopyTransporterFrom == flagValueForSource)
            {
                fieldsToMap.AddRange(ParseMappingConfig("Transporter", mappingXml));
            }

            if (matchRecord.defraimp_CopyCommodityFrom == flagValueForSource)
            {
                fieldsToMap.AddRange(ParseMappingConfig("Commodity", mappingXml));
            }

            return fieldsToMap;
        }

        private static List<string> ParseMappingConfig(string nodeName, string xmlContents)
        {
            // TODO: the legacy generator meant to validate the file against a schema and never did. Text that is not well
            // formed, such as the empty text of a web resource that holds no content, fails with an XmlException, and a
            // section that the file does not hold fails with a null reference. Both are preserved and should be
            // investigated.
            var outputMap = new List<string>();

            var xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(xmlContents);
            var node = xmlDoc.SelectSingleNode("/FieldMappings/" + nodeName);
            var fieldMappingNodes = node.ChildNodes;
            foreach (XmlNode fieldMappingNode in fieldMappingNodes)
            {
                if (fieldMappingNode.Attributes != null)
                {
                    outputMap.Add(fieldMappingNode.OuterXml);
                }
            }

            return outputMap;
        }
    }
}
