namespace Defra.Imports.Application.CommodityIdTypes
{
    using System;
    using System.IO;
    using System.Runtime.Serialization.Json;
    using Defra.Imports.Dataverse.Projections;

    /// <inheritdoc/>
    public sealed class CommodityIdTypesFormatter : ICommodityIdTypesFormatter
    {
        /// <inheritdoc/>
        public string Format(CommodityIdTypesContext target, CommodityIdTypesContext preImage)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            var commodityComplementsJson = FromTargetOrPreImage(target.CommodityComplementsText, preImage?.CommodityComplementsText);
            var identificationOfAnimalsJson = FromTargetOrPreImage(target.IdentificationOfAnimalsText, preImage?.IdentificationOfAnimalsText);
            var formatter = new IdentificationParameterFormatter(FromTargetOrPreImage(target.SpeciesNomination, preImage?.SpeciesNomination));

            // The complements are read first, so malformed ones fail even when there are no parameters to format.
            CommodityComplementObject commodityComplements = null;
            if (!string.IsNullOrEmpty(commodityComplementsJson))
            {
                commodityComplements = Deserialize<CommodityComplementObject>(commodityComplementsJson);
            }

            if (string.IsNullOrEmpty(identificationOfAnimalsJson))
            {
                return null;
            }

            var parameterSet = Deserialize<IdentificationParameterSetObject>(identificationOfAnimalsJson);
            if (parameterSet.IdentificationParameterSet.IdentificationParameter != null)
            {
                formatter.BuildFormattedAttributes(parameterSet, commodityComplements);
            }
            else
            {
                formatter.BuildFormattedAttributes(Deserialize<IdentificationParameterSetList>(identificationOfAnimalsJson), commodityComplements);
            }

            return formatter.CommodityIdTypes;
        }

        // TODO: an empty value on the Target is treated as absent, so a pre-image value is used even when the Update
        // cleared the attribute. This is preserved from the legacy plug-in and should be investigated.
        private static string FromTargetOrPreImage(string target, string preImage)
        {
            if (!string.IsNullOrEmpty(target))
            {
                return target;
            }

            return string.IsNullOrEmpty(preImage) ? string.Empty : preImage;
        }

        // TODO: every apostrophe becomes a double quote so that single-quoted JSON can be read, which breaks a value
        // that contains one. This is preserved from the legacy plug-in and should be investigated.
        private static T Deserialize<T>(string json)
        {
            using (var stream = new MemoryStream())
            {
                var serializer = new DataContractJsonSerializer(typeof(T));

                var writer = new StreamWriter(stream);
                writer.Write(json.Replace("'", "\""));
                writer.Flush();

                stream.Position = 0;
                return (T)serializer.ReadObject(stream);
            }
        }
    }
}
