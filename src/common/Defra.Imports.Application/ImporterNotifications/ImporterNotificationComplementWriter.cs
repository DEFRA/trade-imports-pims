namespace Defra.Imports.Application.ImporterNotifications
{
    using System;
    using System.Globalization;
    using Defra.Imports.Application.ImporterNotifications.Messages;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;

    /// <summary>
    /// Replaces the commodity complements of an importer notification with those in a service bus message. Both
    /// the deletes and the creates are sent in one batch each, which continues on error and returns no responses.
    /// </summary>
    public sealed class ImporterNotificationComplementWriter
    {
        private readonly IOrganizationService service;
        private readonly ImporterNotificationMessageQueries queries;

        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationComplementWriter"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, which sends the batches.</param>
        /// <param name="queries">The queries that find the existing complements.</param>
        public ImporterNotificationComplementWriter(IOrganizationService service, ImporterNotificationMessageQueries queries)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
        }

        /// <summary>
        /// Creates a commodity complement for each trade line item of each consignment item. Nothing is sent when the
        /// notification has no identifier yet, or when a consignment item has no trade line items.
        /// </summary>
        /// <param name="importerNotification">The notification that owns the complements.</param>
        /// <param name="includedConsignmentItem">The consignment items of the message, which may be null.</param>
        public void Create(defraimp_ImporterNotification importerNotification, IncludedConsignmentItem[] includedConsignmentItem)
        {
            if (importerNotification == null || importerNotification.Id == Guid.Empty)
            {
                return;
            }

            if (includedConsignmentItem == null || includedConsignmentItem.Length == 0)
            {
                return;
            }

            foreach (var consignmentItem in includedConsignmentItem)
            {
                this.CreateForTradeLineItems(importerNotification, consignmentItem?.IncludedTradeLineItem);
            }
        }

        /// <summary>Deletes every commodity complement of an existing importer notification.</summary>
        /// <param name="existing">The existing notification.</param>
        public void DeleteExisting(defraimp_ImporterNotification existing)
        {
            var deleteRequests = new OrganizationRequestCollection();

            foreach (var id in this.queries.GetCommodityComplementIds(existing.Id))
            {
                deleteRequests.Add(new DeleteRequest
                {
                    Target = new EntityReference(defraimp_commoditycomplement.EntityLogicalName, id),
                });
            }

            if (deleteRequests.Count > 0)
            {
                // TODO: the batch continues on error and asks for no responses, so a delete or create that fails is not
                // noticed and the message is still reported as processed. This should be investigated, but is preserved
                // by the refactoring.
                this.ExecuteMultiple(deleteRequests);
            }
        }

        private static int? GetNumberOfAnimals(IncludedTradeLineItem lineItem)
        {
            return lineItem.SpecifiedLineTradeDelivery != null && lineItem.SpecifiedLineTradeDelivery.Length > 0
                ? lineItem.SpecifiedLineTradeDelivery[0]?.ProductUnitQuantity?.Content
                : null;
        }

        private static string FormatNumberOfAnimals(int? numberOfAnimals)
        {
            return numberOfAnimals.HasValue ? numberOfAnimals.Value.ToString(CultureInfo.InvariantCulture) : null;
        }

        private static int? GetNumberOfPackages(IncludedTradeLineItem lineItem)
        {
            return lineItem.PhysicalReferencedLogisticsPackage != null && lineItem.PhysicalReferencedLogisticsPackage.Length > 0
                ? lineItem.PhysicalReferencedLogisticsPackage[0]?.ItemQuantity
                : null;
        }

        private static string GetCommodityId(IncludedTradeLineItem lineItem)
        {
            return lineItem.ApplicableClassification?.Length > 0 ? lineItem.ApplicableClassification[0]?.ClassCode?.Value : null;
        }

        private static string GetCommodityDescription(IncludedTradeLineItem lineItem)
        {
            return lineItem.Description != null && lineItem.Description.Length > 0
                ? string.Join(", ", lineItem.Description)
                : null;
        }

        private static defraimp_commoditycomplement BuildCommodityComplement(defraimp_ImporterNotification importerNotification, IncludedTradeLineItem lineItem)
        {
            return new defraimp_commoditycomplement
            {
                defraimp_ImporterNotificationId = importerNotification.ToEntityReference(),
                defraimp_NumberofAnimals = FormatNumberOfAnimals(GetNumberOfAnimals(lineItem)),
                defraimp_NumberofPackages = GetNumberOfPackages(lineItem),
                defraimp_name = lineItem.ScientificName,
                defraimp_commodityid = GetCommodityId(lineItem),
                defraimp_commoditydescription = GetCommodityDescription(lineItem),
                defraimp_speciesname = lineItem.ScientificName,
                defraimp_speciescommonname = lineItem.CommonName,
            };
        }

        private void CreateForTradeLineItems(defraimp_ImporterNotification importerNotification, IncludedTradeLineItem[] includedTradeLineItem)
        {
            if (includedTradeLineItem == null || includedTradeLineItem.Length == 0)
            {
                return;
            }

            var createRequests = new OrganizationRequestCollection();

            foreach (var lineItem in includedTradeLineItem)
            {
                if (lineItem == null)
                {
                    continue;
                }

                var commodityComplement = BuildCommodityComplement(importerNotification, lineItem);
                createRequests.Add(new CreateRequest { Target = commodityComplement });
            }

            if (createRequests.Count > 0)
            {
                this.ExecuteMultiple(createRequests);
            }
        }

        private void ExecuteMultiple(OrganizationRequestCollection requests)
        {
            var request = new ExecuteMultipleRequest
            {
                Settings = new ExecuteMultipleSettings
                {
                    ContinueOnError = true,
                    ReturnResponses = false,
                },
                Requests = requests,
            };

            this.service.Execute(request);
        }
    }
}
