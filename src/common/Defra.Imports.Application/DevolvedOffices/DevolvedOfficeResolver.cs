namespace Defra.Imports.Application.DevolvedOffices
{
    using System;
    using Defra.Imports.Application.ReferenceData;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;

    /// <inheritdoc/>
    public sealed class DevolvedOfficeResolver : IDevolvedOfficeResolver
    {
        private const int MaximumPrefixLength = 4;
        private const string TeamLogicalName = "team";

        private readonly PostcodeRegionQueries postcodeRegions;
        private readonly ConfigurationParameterQueries configurationParameters;

        /// <summary>Initializes a new instance of the <see cref="DevolvedOfficeResolver"/> class.</summary>
        /// <param name="postcodeRegions">The Dataverse queries used to find a postcode region.</param>
        /// <param name="configurationParameters">The Dataverse queries used to read the unknown devolved office.</param>
        public DevolvedOfficeResolver(PostcodeRegionQueries postcodeRegions, ConfigurationParameterQueries configurationParameters)
        {
            this.postcodeRegions = postcodeRegions ?? throw new ArgumentNullException(nameof(postcodeRegions));
            this.configurationParameters = configurationParameters ?? throw new ArgumentNullException(nameof(configurationParameters));
        }

        /// <inheritdoc/>
        public EntityReference Resolve(string postcode)
        {
            if (postcode != null)
            {
                // Only spaces are removed, and the prefixes are matched in lower case, as the legacy plug-in did. The
                // culture-sensitive ToLower of the legacy code became ToLowerInvariant, which gives the same result for
                // the ASCII postcodes in use.
                var sanitisedPostcode = postcode.Replace(" ", string.Empty).ToLowerInvariant();
                for (var length = MaximumPrefixLength; length >= 1; length--)
                {
                    if (sanitisedPostcode.Length >= length
                        && this.postcodeRegions.TryFindDevolvedOffice(sanitisedPostcode.Substring(0, length), out var devolvedOffice))
                    {
                        // TODO: a matching region that has no devolved office returns null, so the caller sets the
                        // attribute to null instead of falling back to the unknown office. This is preserved from the
                        // legacy plug-in and should be investigated.
                        return devolvedOffice;
                    }
                }
            }

            return this.GetUnknownDevolvedOffice();
        }

        private EntityReference GetUnknownDevolvedOffice()
        {
            // TODO: a missing or empty setting fails with an ArgumentNullException, and one that is not a GUID with a
            // FormatException, because the legacy plug-in parsed the value without checking it. This is preserved and
            // should be investigated.
            var unknownDevolvedOffice = this.configurationParameters.GetConfigurationParameterValue(ConfigurationParameters.UnknownDevolvedOfficeKey);
            return new EntityReference(TeamLogicalName, new Guid(unknownDevolvedOffice));
        }
    }
}
