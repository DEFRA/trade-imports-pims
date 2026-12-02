namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Client;

    /// <summary>
    /// Read-only queries over the import risk levels registered for a country and commodity type.
    /// </summary>
    public class CountryCommodityRiskLevelQueries
    {
        private readonly ImportsContext context;

        /// <summary>Initializes a new instance of the <see cref="CountryCommodityRiskLevelQueries"/> class.</summary>
        /// <param name="context">The invocation-local context, which these read-only queries stop tracking.</param>
        public CountryCommodityRiskLevelQueries(ImportsContext context)
        {
            this.context = context ?? throw new ArgumentNullException(nameof(context));

            // These queries are read-only, so avoid change tracking on the invocation-local context.
            this.context.MergeOption = MergeOption.NoTracking;
        }

        /// <summary>
        /// Finds the registration of a country and commodity type. The lookup is not ordered, limited to a single record
        /// or filtered on state, so the first match returned is used.
        /// </summary>
        /// <param name="countryId">The identifier of the country of origin.</param>
        /// <param name="commodityTypeId">The identifier of the commodity type.</param>
        /// <returns>
        /// A record carrying only its import risk level, which is null when the registration has none, or null if no
        /// registration matches.
        /// </returns>
        public defraimp_importcountrycommodityrisklevel Find(Guid countryId, Guid commodityTypeId)
        {
            var query =
                from registration in this.context.defraimp_importcountrycommodityrisklevelSet
                where registration.defraimp_countryid.Id == countryId
                    && registration.defraimp_commoditytypeid.Id == commodityTypeId
                select new defraimp_importcountrycommodityrisklevel
                {
                    defraimp_importrisklevelid = registration.defraimp_importrisklevelid,
                };

            // TODO: the legacy activity read every match and used the first, so this does not add Take(1) and preserves
            // that behaviour. The result for a duplicated registration is arbitrary and an inactive registration can
            // match; both should be investigated.
            return query.FirstOrDefault();
        }
    }
}
