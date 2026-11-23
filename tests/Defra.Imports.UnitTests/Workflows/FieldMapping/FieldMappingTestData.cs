namespace Defra.Imports.UnitTests.Workflows.FieldMapping
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    // Builds the mapping XML held in a web resource and the base 64 content that Dataverse stores for it.
    internal static class FieldMappingTestData
    {
        public const string Generic = "Generic";
        public const string Consignor = "Consignor";
        public const string Consignee = "Consignee";
        public const string PlaceOfDestination = "PlaceOfDestination";
        public const string PlaceOfOrigin = "PlaceOfOrigin";
        public const string Transporter = "Transporter";
        public const string Commodity = "Commodity";

        public const string CopyConsignorFrom = "defraimp_copyconsignorfrom";
        public const string CopyConsigneeFrom = "defraimp_copyconsigneefrom";
        public const string CopyPlaceOfDestinationFrom = "defraimp_copyplaceofdestinationfrom";
        public const string CopyPlaceOfOriginFrom = "defraimp_copyplaceoforiginfrom";
        public const string CopyTransporterFrom = "defraimp_copytransporterfrom";
        public const string CopyCommodityFrom = "defraimp_copycommodityfrom";

        // The sections of a match mapping that a copy flag chooses, in the order in which the legacy generator adds
        // them after the generic one.
        public static readonly string[] Sections = { Consignor, Consignee, PlaceOfDestination, PlaceOfOrigin, Transporter, Commodity };

        // The match record columns that choose the source of each section, in the order of the section list above.
        public static readonly string[] Flags =
        {
            CopyConsignorFrom,
            CopyConsigneeFrom,
            CopyPlaceOfDestinationFrom,
            CopyPlaceOfOriginFrom,
            CopyTransporterFrom,
            CopyCommodityFrom,
        };

        public static string SourceField(string section)
        {
            return "src_" + section.ToLowerInvariant();
        }

        public static string TargetField(string section)
        {
            return "dst_" + section.ToLowerInvariant();
        }

        public static string Mapping(string from, string to)
        {
            return "<FieldMapping mapfrom=\"" + from + "\" mapto=\"" + to + "\" />";
        }

        // A plain mapping file, as the two activities that take a web resource directly read it.
        public static string Mappings(params string[] fromToPairs)
        {
            var nodes = new StringBuilder();
            for (var index = 0; index < fromToPairs.Length; index += 2)
            {
                nodes.Append(Mapping(fromToPairs[index], fromToPairs[index + 1]));
            }

            return "<FieldMappings>" + nodes + "</FieldMappings>";
        }

        // A match mapping file, with one field mapped in each of the seven sections unless a section is replaced.
        public static string MatchMappings(IDictionary<string, string> replacements = null)
        {
            var sections = new StringBuilder();
            foreach (var section in new[] { Generic }.Concat(Sections))
            {
                var content = replacements != null && replacements.TryGetValue(section, out var replacement)
                    ? replacement
                    : Mapping(SourceField(section), TargetField(section));
                sections.Append("<" + section + ">" + content + "</" + section + ">");
            }

            return "<FieldMappings>" + sections + "</FieldMappings>";
        }

        public static string Base64(string text, bool withByteOrderMark)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            if (withByteOrderMark)
            {
                bytes = Encoding.UTF8.GetPreamble().Concat(bytes).ToArray();
            }

            return Convert.ToBase64String(bytes);
        }
    }
}
