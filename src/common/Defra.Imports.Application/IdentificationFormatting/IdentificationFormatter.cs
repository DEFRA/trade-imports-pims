namespace Defra.Imports.Application.IdentificationFormatting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Runtime.Serialization.Json;
    using System.Text;
    using Defra.Imports.Dataverse.Projections;

    /// <inheritdoc/>
    public sealed class IdentificationFormatter : IIdentificationFormatter
    {
        private const string NumberOfAnimalsKey = "imp_number_animal";
        private const string QuantityKey = "quantity";
        private const string WeightKey = "imp_weight";

        /// <inheritdoc/>
        public IdentificationFormatResult Format(FormatIdentificationContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var result = new IdentificationFormatResult();

            // TODO: any failure stops the formatting after the values that were already produced, and the caller still
            // applies them, so the importer notification can be left partly formatted. This is preserved from the
            // legacy plug-in and should be investigated.
            try
            {
                var complements = FormatCommodityComplements(context, result);
                FormatIdentification(context.IdentificationJson, complements, result);
            }
            catch (Exception exception)
            {
                result.Failure = exception;
            }

            return result;
        }

        private static List<NotificationCommodityComplement> FormatCommodityComplements(FormatIdentificationContext context, IdentificationFormatResult result)
        {
            var complements = Deserialize<NotificationCommodityComplement>(context.CommodityComplementsJson);

            // Complements that come only from the pre-image are read for the species names, but not formatted.
            if (context.HoldsCommodityComplements && !string.IsNullOrEmpty(context.CommodityComplementsJson))
            {
                var text = new StringBuilder();
                foreach (var complement in complements)
                {
                    AppendLine(text, "CommodityID: ", complement.CommodityId);
                    AppendLine(text, "Commodity Description: ", complement.CommodityDescription);
                    AppendLine(text, "Complement ID: ", complement.ComplementId.ToString(CultureInfo.CurrentCulture));
                    AppendLine(text, "Complement Name: ", complement.ComplementName);
                    AppendLine(text, "SpeciesID: ", complement.SpeciesId);
                    AppendLine(text, "Species Name: ", complement.SpeciesName);
                    AppendLine(text, "Species Type: ", complement.SpeciesType);
                    AppendLine(text, "Species Class Name: ", complement.SpeciesClassName);
                    AppendLine(text, "Species Class: ", complement.SpeciesClass);
                    AppendLine(text, "Species Nomination: ", complement.SpeciesNomination);
                    AppendLine(text, "Species Common Name: ", complement.SpeciesCommonName);
                    text.Append(Environment.NewLine).Append("-------------").Append(Environment.NewLine);
                }

                result.FormattedCommodityComplements = text.ToString();
            }

            return complements;
        }

        private static void FormatIdentification(string json, List<NotificationCommodityComplement> complements, IdentificationFormatResult result)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            var identifications = Deserialize<NotificationIdentification>(json);

            var text = new StringBuilder();
            var commodityIdTypes = new StringBuilder();
            var speciesName = string.Empty;
            var numberOfAnimals = 0;
            foreach (var identification in identifications)
            {
                // TODO: the species name and the identifier types are kept across the entries. An entry with no species
                // identifier, or none that matches, can therefore use the species name of an earlier one, and the
                // identifier types of every earlier entry are repeated in the text of each later one. This is preserved
                // from the legacy plug-in and should be investigated.
                if (identification.SpeciesId != null && complements != null && complements.Any())
                {
                    speciesName = complements
                        .Where(complement => complement.SpeciesId.Trim() == identification.SpeciesId.Trim())
                        .Select(complement => complement.SpeciesNomination)
                        .FirstOrDefault();
                }

                AppendLine(text, "ComplementID: ", identification.ComplementId.ToString(CultureInfo.CurrentCulture));
                AppendLine(text, "SpeciesID: ", identification.SpeciesId);
                text.Append(Environment.NewLine);

                if (identification.KeyDataPairs != null)
                {
                    foreach (var pair in identification.KeyDataPairs)
                    {
                        text.Append(pair.Key).Append(": ").Append(pair.Data).Append(Environment.NewLine).Append(Environment.NewLine);

                        // TODO: the quantity and the weight are written as soon as they are read, so a later failure
                        // leaves them written, and a quantity is replaced by a positive number of animals after the loop.
                        // This is preserved from the legacy plug-in and should be investigated.
                        if (pair.Key.Equals(NumberOfAnimalsKey, StringComparison.OrdinalIgnoreCase))
                        {
                            numberOfAnimals += Convert.ToInt32(pair.Data.Trim(), CultureInfo.CurrentCulture);
                        }
                        else if (pair.Key.Equals(QuantityKey, StringComparison.OrdinalIgnoreCase))
                        {
                            result.NumberOfAnimals = Convert.ToInt32(pair.Data.Trim(), CultureInfo.CurrentCulture);
                        }
                        else if (pair.Key.Equals(WeightKey, StringComparison.OrdinalIgnoreCase))
                        {
                            result.Weight = pair.Data.Trim();
                        }
                    }
                }

                text.Append("Identifiers:").Append(Environment.NewLine);
                if (identification.Identifiers != null)
                {
                    foreach (var identifier in identification.Identifiers)
                    {
                        AddIdentifier(commodityIdTypes, speciesName, identifier);
                    }
                }

                text.Append(commodityIdTypes.ToString());
                text.Append("-----------------").Append(Environment.NewLine).Append(Environment.NewLine);
            }

            if (numberOfAnimals > 0)
            {
                result.NumberOfAnimals = numberOfAnimals;
            }

            result.FormattedIdentification = text.ToString();
            result.CommodityIdTypes = commodityIdTypes.ToString();
        }

        private static void AddIdentifier(StringBuilder commodityIdTypes, string speciesName, NotificationIdentifier identifier)
        {
            // TODO: an identifier with no data fails with a null reference, which fails the whole formatting. This is
            // preserved from the legacy plug-in and should be investigated.
            var data = identifier.Data;
            var values = new StringBuilder();
            if (!string.IsNullOrEmpty(speciesName))
            {
                values.Append("SpeciesName: ").Append(speciesName).Append("; ");
            }

            if (data.HorseName != null)
            {
                values.Append("HorseName: ").Append(data.HorseName).Append("; ");
            }

            if (data.Microchip != null)
            {
                values.Append("Microchip: ").Append(data.Microchip).Append("; ");
            }

            if (data.Passport != null)
            {
                values.Append("Passport: ").Append(data.Passport).Append("; ");
            }

            if (data.LegRing != null)
            {
                values.Append("leg_ring: ").Append(data.LegRing).Append("; ");
            }

            if (data.Tattoo != null)
            {
                values.Append("tattoo: ").Append(data.Tattoo).Append("; ");
            }

            commodityIdTypes.Append(values.ToString()).Append(Environment.NewLine).Append(Environment.NewLine);
        }

        private static void AppendLine(StringBuilder text, string label, string value)
        {
            text.Append(label).Append(value ?? string.Empty).Append(Environment.NewLine);
        }

        // TODO: the single quotes of the JSON are replaced by double quotes before it is read, so an apostrophe inside a
        // value makes it invalid. This is preserved from the legacy plug-in and should be investigated.
        private static List<T> Deserialize<T>(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return new List<T>();
            }

            using (var stream = new MemoryStream())
            {
                var serializer = new DataContractJsonSerializer(typeof(List<T>));

                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true))
                {
                    writer.Write(json.Replace("'", "\""));
                }

                stream.Position = 0;
                return (List<T>)serializer.ReadObject(stream);
            }
        }
    }
}
