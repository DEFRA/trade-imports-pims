namespace Defra.Imports.Application.ImporterNotifications
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Defra.Imports.Application.ImporterNotifications.Messages;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.Logging;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;

    /// <summary>
    /// Writes the commodity complements of an importer notification from the consignment items of a service bus
    /// message. A new notification carries its complements with it, as related entities of its own create, so that
    /// they are created together. An existing notification has its complements deleted and created in batches, which
    /// continue on error and return their responses, so that a fault in a batch is logged.
    /// </summary>
    public sealed class ImporterNotificationComplementWriter
    {
        // The legacy processor traced under the name of its class, so the trace output keeps that name.
        private const string LogTag = "ProcessINSASBMessage";

        private readonly IOrganizationService service;
        private readonly ImporterNotificationMessageQueries queries;
        private readonly ILogWriter logger;

        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationComplementWriter"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, which sends the batches.</param>
        /// <param name="queries">The queries that find the existing complements.</param>
        /// <param name="logger">The log writer.</param>
        public ImporterNotificationComplementWriter(IOrganizationService service, ImporterNotificationMessageQueries queries, ILogWriter logger)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Attaches a commodity complement for each trade line item of each consignment item to a notification that is
        /// yet to be created. All of the complements are added as one collection under the relationship of the
        /// notification to its complements, which the create of the notification then creates with it. A complement
        /// has no lookup to the notification, as the relationship links it. Nothing is attached when there are no
        /// trade line items.
        /// </summary>
        /// <param name="importerNotification">The notification that is to own the complements.</param>
        /// <param name="includedConsignmentItem">The consignment items of the message, which may be null.</param>
        public void Attach(defraimp_ImporterNotification importerNotification, IncludedConsignmentItem[] includedConsignmentItem)
        {
            if (includedConsignmentItem == null || includedConsignmentItem.Length == 0)
            {
                return;
            }

            var related = new EntityCollection();

            foreach (var consignmentItem in includedConsignmentItem)
            {
                foreach (var lineItem in GetLineItems(consignmentItem))
                {
                    related.Entities.Add(this.BuildCommodityComplement(importerNotification.ToEntityReference(), lineItem, false));
                }
            }

            if (related.Entities.Count > 0)
            {
                var relationship = new Relationship(defraimp_commoditycomplement.Fields.defraimp_importernotification_defraimp_commoditycomplement_ImporterNotification);
                importerNotification.RelatedEntities.Add(relationship, related);
            }
        }

        /// <summary>
        /// Creates a commodity complement for each trade line item of each consignment item of an existing
        /// notification, one batch for each consignment item that has any. Null consignment items and trade line items
        /// are skipped.
        /// </summary>
        /// <param name="importerNotification">A reference to the existing notification, which each complement looks up.</param>
        /// <param name="includedConsignmentItem">The consignment items of the message, which may be null.</param>
        public void Create(EntityReference importerNotification, IncludedConsignmentItem[] includedConsignmentItem)
        {
            if (includedConsignmentItem == null || includedConsignmentItem.Length == 0)
            {
                return;
            }

            foreach (var consignmentItem in includedConsignmentItem)
            {
                var createRequests = new OrganizationRequestCollection();

                foreach (var lineItem in GetLineItems(consignmentItem))
                {
                    createRequests.Add(new CreateRequest { Target = this.BuildCommodityComplement(importerNotification, lineItem, true) });
                }

                if (createRequests.Count > 0)
                {
                    this.ExecuteMultiple(createRequests);
                }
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
                this.ExecuteMultiple(deleteRequests);
            }
        }

        // The trade line items of a consignment item that are not null, in order. A null consignment item, or one
        // without trade line items, has none.
        private static IEnumerable<IncludedTradeLineItem> GetLineItems(IncludedConsignmentItem consignmentItem)
        {
            var lineItems = consignmentItem?.IncludedTradeLineItem;
            return lineItems == null
                ? Enumerable.Empty<IncludedTradeLineItem>()
                : lineItems.Where(lineItem => lineItem != null);
        }

        private int? GetNumberOfAnimals(IncludedTradeLineItem lineItem)
        {
            var numberOfAnimals = lineItem.SpecifiedLineTradeDelivery != null && lineItem.SpecifiedLineTradeDelivery.Length > 0
                ? lineItem.SpecifiedLineTradeDelivery[0]?.ProductUnitQuantity?.Content
                : null;
            if (numberOfAnimals == null)
            {
                this.logger.Log(Severity.Info, LogTag, "No number of animals identified");
            }

            return numberOfAnimals;
        }

        private string FormatNumberOfAnimals(int? numberOfAnimals)
        {
            var stringAnimals = numberOfAnimals.HasValue ? numberOfAnimals.Value.ToString(CultureInfo.InvariantCulture) : null;
            if (stringAnimals == null)
            {
                this.logger.Log(Severity.Info, LogTag, "Could not format string number of animals");
            }

            return stringAnimals;
        }

        private int? GetNumberOfPackages(IncludedTradeLineItem lineItem)
        {
            var numberOfPackages = lineItem.PhysicalReferencedLogisticsPackage != null && lineItem.PhysicalReferencedLogisticsPackage.Length > 0
                ? lineItem.PhysicalReferencedLogisticsPackage[0]?.ItemQuantity
                : null;
            if (numberOfPackages == null)
            {
                this.logger.Log(Severity.Info, LogTag, "Could not find value for number of packages");
            }

            return numberOfPackages;
        }

        private string GetCommodityId(IncludedTradeLineItem lineItem)
        {
            var commodityId = lineItem.ApplicableClassification?.Length > 0 ? lineItem.ApplicableClassification[0]?.ClassCode?.Value : null;
            if (commodityId == null)
            {
                this.logger.Log(Severity.Info, LogTag, "Could not find commodity ID");
            }

            return commodityId;
        }

        private string GetCommodityDescription(IncludedTradeLineItem lineItem)
        {
            var description = lineItem.Description != null && lineItem.Description.Length > 0
                ? string.Join(", ", lineItem.Description)
                : null;
            if (description == null)
            {
                this.logger.Log(Severity.Info, LogTag, "Could not find commodity description");
            }

            return description;
        }

        // The lookup to the notification is set only when the complement is created on its own, for an existing
        // notification. A complement attached to a new notification is linked by its relationship.
        private defraimp_commoditycomplement BuildCommodityComplement(EntityReference importerNotification, IncludedTradeLineItem lineItem, bool isUpdate)
        {
            return new defraimp_commoditycomplement
            {
                defraimp_ImporterNotificationId = isUpdate ? importerNotification : null,
                defraimp_NumberofAnimals = this.FormatNumberOfAnimals(this.GetNumberOfAnimals(lineItem)),
                defraimp_NumberofPackages = this.GetNumberOfPackages(lineItem),
                defraimp_name = lineItem.ScientificName,
                defraimp_commodityid = this.GetCommodityId(lineItem),
                defraimp_commoditydescription = this.GetCommodityDescription(lineItem),
                defraimp_speciesname = lineItem.ScientificName,
                defraimp_speciescommonname = lineItem.CommonName,
            };
        }

        // TODO: the batch continues on error, so a delete or create that fails is logged but the message is still
        // reported as processed. This should be investigated, but is preserved by the refactoring.
        private void ExecuteMultiple(OrganizationRequestCollection requests)
        {
            var request = new ExecuteMultipleRequest
            {
                Settings = new ExecuteMultipleSettings
                {
                    ContinueOnError = true,
                    ReturnResponses = true,
                },
                Requests = requests,
            };

            var response = (ExecuteMultipleResponse)this.service.Execute(request);
            if (response.IsFaulted)
            {
                var faultMessages = response.Responses
                    .Where(r => r.Fault != null)
                    .Select(r => r.Fault.Message)
                    .ToList();
                this.logger.Log(Severity.Error, LogTag, $"ExecuteMultiple completed with fault {string.Join(", ", faultMessages)}");
            }
        }
    }
}
