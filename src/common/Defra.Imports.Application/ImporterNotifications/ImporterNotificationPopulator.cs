namespace Defra.Imports.Application.ImporterNotifications
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Defra.Imports.Application.ImporterNotifications.Messages;
    using Defra.Imports.Dataverse.Model;

    /// <summary>
    /// Maps the content of a service bus message onto an importer notification. It reads and writes nothing in
    /// Dataverse: the countries it needs are resolved by the caller.
    /// </summary>
    public static class ImporterNotificationPopulator
    {
        /// <summary>
        /// Populates the importer notification fields based on the INSObject data. The caller reads the countries before calling this.
        /// </summary>
        /// <param name="importerNotification">Importer notification to populate.</param>
        /// <param name="insObject">Data object to populate from.</param>
        /// <param name="isUpdate">Indicates whether the operation is an update.</param>
        /// <param name="countries">Dictionary of country codes to defra_country entities.</param>
        /// <returns>The populated importer notification entity.</returns>
        public static defraimp_ImporterNotification Populate(defraimp_ImporterNotification importerNotification, INSObject insObject, bool isUpdate, Dictionary<string, defra_country> countries)
        {
            importerNotification.defraimp_AggregateVersion = insObject.AggregateVersion;
            importerNotification.defraimp_type = ResolveNotificationType(insObject.Data?.Type);

            ApplySubmissionDetails(importerNotification, insObject);

            if (isUpdate)
            {
                ApplyLastUpdatedDetails(importerNotification, insObject);
            }

            if (insObject.Data?.ExchangedDocument != null)
            {
                importerNotification = PopulateExchangedDocumentInformation(importerNotification, insObject, isUpdate, countries);
            }

            if (insObject.Data?.SpecifiedConsignment != null)
            {
                importerNotification = PopulateConsignmentDetails(importerNotification, insObject, countries);
            }

            return importerNotification;
        }

        /// <summary>
        /// Populating the exchanged document information from the INSObject into the importer notification entity.
        /// </summary>
        /// <param name="importerNotification">Importer notification to be updated.</param>
        /// <param name="insObject">INS object with the information to update.</param>
        /// <param name="isUpdate">Is the importer notification being updated or created.</param>
        /// <param name="countries">Dictionary of country codes to defra_country entities.</param>
        /// <returns>Updated importer notification entity.</returns>
        private static defraimp_ImporterNotification PopulateExchangedDocumentInformation(defraimp_ImporterNotification importerNotification, INSObject insObject, bool isUpdate, Dictionary<string, defra_country> countries)
        {
            var document = insObject.Data.ExchangedDocument;

            importerNotification.defraimp_Name = document.Identifier;
            importerNotification.defraimp_TraderReference = document.TraderAssignedId;
            importerNotification.defraimp_Version = document.VersionId;
            importerNotification.defraimp_status = ResolveNotificationStatus(document.NotificationStatusCode);

            ApplyIssuerDetails(importerNotification, document.Issuer, countries);

            return importerNotification;
        }

        /// <summary>
        /// Populate Consignment level information from the INSObject into the importer notification entity.
        /// </summary>
        /// <param name="importerNotification">Importer notification to be populated.</param>
        /// <param name="insObject">INSObject containing consignment details.</param>
        /// <param name="countries">Dictionary of country codes to defra_country entities.</param>
        /// <returns>Populated importer notification entity.</returns>
        private static defraimp_ImporterNotification PopulateConsignmentDetails(defraimp_ImporterNotification importerNotification, INSObject insObject, Dictionary<string, defra_country> countries)
        {
            var consignment = insObject.Data.SpecifiedConsignment;

            ApplyOriginDetails(importerNotification, consignment, countries);
            ApplyConsigneeDetails(importerNotification, consignment.ConsigneeParty, countries);
            ApplyImporterDetails(importerNotification, consignment.Importer, countries);
            ApplyConsignorDetails(importerNotification, consignment.ConsignorParty, countries);
            ApplyPlaceOfOriginDetails(importerNotification, consignment.DespatchParty, countries);
            ApplyPlaceOfDestinationDetails(importerNotification, consignment, countries);
            ApplyTransporterDetails(importerNotification, consignment.Carrier, countries);
            ApplyTransportMovementDetails(importerNotification, consignment);

            if (consignment.FinalDestinationLocation != null)
            {
                importerNotification.defraimp_cphnumber = consignment.FinalDestinationLocation.Identifier;
            }

            if (consignment.UnloadingBaseportLocation != null)
            {
                importerNotification.defraimp_portofentry = consignment.UnloadingBaseportLocation.Identifier;
            }

            return importerNotification;
        }

        /// <summary>
        /// Formats an address into a single line string.
        /// </summary>
        /// <param name="line1">Address line 1.</param>
        /// <param name="line2">Address line 2.</param>
        /// <param name="city">City name.</param>
        /// <param name="postcode">Postcode.</param>
        /// <returns>Formatted address string.</returns>
        private static string FormatAddress(string line1, string line2, string city, string postcode)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(line1))
            {
                parts.Add(line1);
            }

            if (!string.IsNullOrWhiteSpace(line2))
            {
                parts.Add(line2);
            }

            if (!string.IsNullOrWhiteSpace(city))
            {
                parts.Add(city);
            }

            if (!string.IsNullOrWhiteSpace(postcode))
            {
                parts.Add(postcode);
            }

            return string.Join(", ", parts);
        }

        /// <summary>
        /// Compares two postal addresses to determine if they are the same.
        /// </summary>
        /// <param name="address1">First postal address.</param>
        /// <param name="address2">Second postal address.</param>
        /// <returns>True if addresses match, false otherwise.</returns>
        private static bool IsSameAddress(PostalAddress address1, PostalAddress address2)
        {
            if (address1 == null && address2 == null)
            {
                return true;
            }

            if (address1 == null || address2 == null)
            {
                return false;
            }

            return string.Equals(address1.LineOne, address2.LineOne, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.LineTwo, address2.LineTwo, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.CityName, address2.CityName, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.PostcodeCode, address2.PostcodeCode, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.CountryId, address2.CountryId, StringComparison.OrdinalIgnoreCase);
        }

        // TODO: the status changes are ordered by their date text rather than as dates, so day-first dates can sort
        // wrongly. This should be investigated, but is preserved by the refactoring.
        private static StatusChange GetStatusChange(INSObject insObject, Func<StatusChange, bool> predicate, bool ascending)
        {
            if (insObject.StatusChanges == null || insObject.StatusChanges.Length == 0)
            {
                return null;
            }

            var ordered = ascending
                ? insObject.StatusChanges.OrderBy(sc => sc.DateChanged)
                : insObject.StatusChanges.OrderByDescending(sc => sc.DateChanged);

            return ordered.FirstOrDefault(predicate);
        }

        private static void ApplyOriginDetails(defraimp_ImporterNotification importerNotification, SpecifiedConsignment consignment, Dictionary<string, defra_country> countries)
        {
            if (consignment.OriginCountry?.Code != null && countries.TryGetValue(consignment.OriginCountry.Code.Value, out var originCountry))
            {
                importerNotification.defraimp_CountryofOriginId = originCountry.ToEntityReference();
            }

            if (consignment.OriginCountry?.SubordinateTradeCountrySubDivision != null &&
                consignment.OriginCountry.SubordinateTradeCountrySubDivision.Length > 0)
            {
                importerNotification.defraimp_commoditiesregionoforigin =
                    consignment.OriginCountry.SubordinateTradeCountrySubDivision[0].Identifier;
            }
        }

        private static void ApplyConsigneeDetails(defraimp_ImporterNotification importerNotification, Party consignee, Dictionary<string, defra_country> countries)
        {
            if (consignee == null)
            {
                return;
            }

            importerNotification.defraimp_consigneecompanyname = consignee.Name;

            if (consignee.PostalAddress != null)
            {
                var address = consignee.PostalAddress;
                importerNotification.defraimp_consigneeaddressaddressline1 = address.LineOne;
                importerNotification.defraimp_consigneeaddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_consigneeaddresscity = address.CityName;
                importerNotification.defraimp_consigneeaddresspostalzipcode = address.PostcodeCode;

                // TODO: an address with no country identifier makes this lookup throw, which rejects the whole message
                // (the same lookup is made for every party). This should be investigated, but is preserved by the
                // refactoring.
                if (countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_ConsigneeAddressCountryId = country.ToEntityReference();
                }
            }

            if (consignee.DefinedContact != null && consignee.DefinedContact.Length > 0)
            {
                var contact = consignee.DefinedContact[0];
                importerNotification.defraimp_consigneeaddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_consigneeaddresstelephone = contact.TelephoneUniversalCommunication;
            }
        }

        private static void ApplyImporterDetails(defraimp_ImporterNotification importerNotification, Party importer, Dictionary<string, defra_country> countries)
        {
            if (importer == null)
            {
                return;
            }

            importerNotification.defraimp_importercompanyname = importer.Name;

            if (importer.PostalAddress != null)
            {
                var address = importer.PostalAddress;
                importerNotification.defraimp_importeraddressaddressline1 = address.LineOne;
                importerNotification.defraimp_importeraddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_importeraddresscity = address.CityName;
                importerNotification.defraimp_importeraddresspostalzipcode = address.PostcodeCode;

                if (countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_ImporterAddressCountryid = country.ToEntityReference();
                }
            }

            if (importer.DefinedContact != null && importer.DefinedContact.Length > 0)
            {
                var contact = importer.DefinedContact[0];
                importerNotification.defraimp_importeraddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_importeraddresstelephone = contact.TelephoneUniversalCommunication;
            }
        }

        private static void ApplyConsignorDetails(defraimp_ImporterNotification importerNotification, Party consignor, Dictionary<string, defra_country> countries)
        {
            if (consignor == null)
            {
                return;
            }

            importerNotification.defraimp_consignorcompanyname = consignor.Name;

            if (consignor.PostalAddress != null)
            {
                var address = consignor.PostalAddress;
                importerNotification.defraimp_consignoraddressaddressline1 = address.LineOne;
                importerNotification.defraimp_consignoraddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_consignoraddresscity = address.CityName;
                importerNotification.defraimp_consignoraddresspostalzipcode = address.PostcodeCode;

                if (countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_ConsignorAddressCountryid = country.ToEntityReference();
                }
            }

            if (consignor.DefinedContact != null && consignor.DefinedContact.Length > 0)
            {
                var contact = consignor.DefinedContact[0];
                importerNotification.defraimp_consignoraddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_consignoraddresstelephone = contact.TelephoneUniversalCommunication;
            }
        }

        private static void ApplyPlaceOfOriginDetails(defraimp_ImporterNotification importerNotification, Party despatchParty, Dictionary<string, defra_country> countries)
        {
            if (despatchParty == null)
            {
                return;
            }

            importerNotification.defraimp_PlaceofOriginCompanyName = despatchParty.Name;

            if (despatchParty.PostalAddress != null)
            {
                var address = despatchParty.PostalAddress;
                importerNotification.defraimp_PlaceofOriginAddressLine1 = address.LineOne;
                importerNotification.defraimp_PlaceofOriginAddressLine2 = address.LineTwo;
                importerNotification.defraimp_PlaceofOriginCity = address.CityName;
                importerNotification.defraimp_PlaceofOriginPostcode = address.PostcodeCode;

                if (countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_PlaceofOriginCountryId = country.ToEntityReference();
                }
            }

            if (despatchParty.DefinedContact != null && despatchParty.DefinedContact.Length > 0)
            {
                var contact = despatchParty.DefinedContact[0];
                importerNotification.defraimp_PlaceofOriginEmail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_PlaceofOriginPhone = contact.TelephoneUniversalCommunication;
            }
        }

        private static void ApplyPlaceOfDestinationDetails(defraimp_ImporterNotification importerNotification, SpecifiedConsignment consignment, Dictionary<string, defra_country> countries)
        {
            var deliveryParty = consignment.DeliveryParty;

            if (deliveryParty == null)
            {
                return;
            }

            importerNotification.defraimp_placeofdestinationcompanyname = deliveryParty.Name;

            if (deliveryParty.PostalAddress != null)
            {
                var address = deliveryParty.PostalAddress;
                importerNotification.defraimp_placeofdestinationaddressaddressline1 = address.LineOne;
                importerNotification.defraimp_placeofdestinationaddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_placeofdestinationaddresscity = address.CityName;
                importerNotification.defraimp_placeofdestinationaddresspostalzipcode = address.PostcodeCode;

                if (countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_PlaceofDestinationCountryid = country.ToEntityReference();
                }
            }

            if (deliveryParty.DefinedContact != null && deliveryParty.DefinedContact.Length > 0)
            {
                var contact = deliveryParty.DefinedContact[0];
                importerNotification.defraimp_placeofdestinationaddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_placeofdestinationaddresstelephone = contact.TelephoneUniversalCommunication;
            }

            importerNotification.defraimp_isplaceofdestinationthepermanentaddress =
                ResolvePermanentAddressFlag(consignment, deliveryParty.PostalAddress);
        }

        private static bool? ResolvePermanentAddressFlag(SpecifiedConsignment consignment, PostalAddress destinationAddress)
        {
            var firstItem = consignment.IncludedConsignmentItem?.Length > 0
                ? consignment.IncludedConsignmentItem[0]
                : null;

            var tradeLineItem = firstItem?.IncludedTradeLineItem?.Length > 0
                ? firstItem.IncludedTradeLineItem[0]
                : null;

            var productInstance = tradeLineItem?.IndividualTradeProductInstance?.Length > 0
                ? tradeLineItem.IndividualTradeProductInstance[0]
                : null;

            if (productInstance?.PermanentLocation == null)
            {
                return null;
            }

            return IsSameAddress(destinationAddress, productInstance.PermanentLocation.PostalAddress);
        }

        private static void ApplyTransporterDetails(defraimp_ImporterNotification importerNotification, Carrier transporter, Dictionary<string, defra_country> countries)
        {
            if (transporter == null)
            {
                return;
            }

            importerNotification.defraimp_transportercompanyname = transporter.Name;
            importerNotification.defraimp_transporterapprovalnumber = transporter.Identifier;

            if (transporter.PostalAddress != null)
            {
                var address = transporter.PostalAddress;
                importerNotification.defraimp_transporteraddressaddressline1 = address.LineOne;
                importerNotification.defraimp_transporteraddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_transporteraddresscity = address.CityName;
                importerNotification.defraimp_transporteraddresspostalzipcode = address.PostcodeCode;

                if (countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_TransporterAddressCountryid = country.ToEntityReference();
                }
            }

            // TODO - check we want to take first party type code in this scenario
            if (transporter.PartyTypeCode != null && transporter.PartyTypeCode.Length > 0)
            {
                importerNotification.defraimp_transportertype = transporter.PartyTypeCode[0].Value;
            }

            // TODO - transporter status and approval number
        }

        private static void ApplyTransportMovementDetails(defraimp_ImporterNotification importerNotification, SpecifiedConsignment consignment)
        {
            if (consignment.MainCarriageLogisticsTransportMovement == null ||
                consignment.MainCarriageLogisticsTransportMovement.Length == 0)
            {
                return;
            }

            var transport = consignment.MainCarriageLogisticsTransportMovement[0];

            if (transport.ArrivalEvent != null && transport.ArrivalEvent.Length > 0)
            {
                var cultureInfo = new CultureInfo("en-GB");
                importerNotification.defraimp_ArrivalDate = DateTime.TryParse(
                    transport.ArrivalEvent[0].ScheduledOccurrenceDateTime, cultureInfo, DateTimeStyles.None, out var arrivalDate)
                    ? arrivalDate
                    : (DateTime?)null;
            }

            importerNotification.defraimp_MeansofTransporttoEntryPointType = ResolveMeansOfTransportType(transport.ModeCode);
            importerNotification.defraimp_MeansofTransporttoEntryPointId = transport.Identifier;

            if (transport.TransportContractRelatedReferencedDocument != null &&
                transport.TransportContractRelatedReferencedDocument.Length > 0)
            {
                importerNotification.defraimp_MeansofTransporttoEntryPointDocument =
                    transport.TransportContractRelatedReferencedDocument[0].Identifier;
            }
        }

        private static string ResolveMeansOfTransportType(int? modeCode)
        {
            switch (modeCode)
            {
                case 1: return "Ship";
                case 2: return "Railway Wagon";
                case 3: return "Road Vehicle";
                case 4: return "Aeroplane";
                default: return null;
            }
        }

        private static defraimp_importernotificationstatus ResolveNotificationStatus(string statusCode)
        {
            switch (statusCode)
            {
                case "SUBMITTED":
                    return defraimp_importernotificationstatus.Submitted;
                case "AMEND":
                    return defraimp_importernotificationstatus.Amend;
                case "DRAFT":
                    return defraimp_importernotificationstatus.Draft;
                case "DELETED":
                    return defraimp_importernotificationstatus.Deleted;
                default:
                    throw new InvalidOperationException($"Unsupported notification status code '{statusCode}'.");
            }
        }

        private static void ApplyIssuerDetails(defraimp_ImporterNotification importerNotification, Issuer issuer, Dictionary<string, defra_country> countries)
        {
            if (issuer == null)
            {
                return;
            }

            importerNotification.defraimp_personresponsiblecompanyname = issuer.Name;

            if (issuer.PostalAddress != null)
            {
                var address = issuer.PostalAddress;
                importerNotification.defraimp_personresponsibleaddress =
                    FormatAddress(address.LineOne, address.LineTwo, address.CityName, address.PostcodeCode);

                if (countries.TryGetValue(address.CountryId, out var personResponsibleCountry))
                {
                    importerNotification.defraimp_PersonResponsibleCountryId = personResponsibleCountry.ToEntityReference();
                }
            }

            if (issuer.DefinedContact != null && issuer.DefinedContact.Length > 0)
            {
                var contact = issuer.DefinedContact[0];
                importerNotification.defraimp_personresponsiblename = contact.PersonName;
                importerNotification.defraimp_personresponsibleemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_personresponsiblephone = contact.TelephoneUniversalCommunication;
            }
        }

        private static defraimp_importernotificationtype ResolveNotificationType(string type)
        {
            return !string.IsNullOrWhiteSpace(type) && type.Equals("GBN-AG", StringComparison.OrdinalIgnoreCase)
                ? defraimp_importernotificationtype.GBNAG
                : defraimp_importernotificationtype.CHEDA;
        }

        private static void ApplySubmissionDetails(defraimp_ImporterNotification importerNotification, INSObject insObject)
        {
            var submittedStatusChange = GetStatusChange(insObject, sc => sc.Status == "SUBMITTED", ascending: true);

            if (submittedStatusChange == null)
            {
                return;
            }

            var cultureInfo = new CultureInfo("en-GB");
            if (DateTime.TryParse(submittedStatusChange.DateChanged, cultureInfo, DateTimeStyles.None, out var submissionDate))
            {
                importerNotification.defraimp_submissiondate = submissionDate;
            }

            if (submittedStatusChange.Actor != null)
            {
                importerNotification.defraimp_submittedbydisplayname = submittedStatusChange.Actor.DisplayName;
            }
        }

        private static void ApplyLastUpdatedDetails(defraimp_ImporterNotification importerNotification, INSObject insObject)
        {
            var lastStatusChange = GetStatusChange(insObject, sc => true, ascending: false);

            if (lastStatusChange == null)
            {
                return;
            }

            var cultureInfo = new CultureInfo("en-GB");
            if (DateTime.TryParse(lastStatusChange.DateChanged, cultureInfo, DateTimeStyles.None, out var updatedDate))
            {
                importerNotification.defraimp_lastupdated = updatedDate;
            }

            if (lastStatusChange.Actor != null)
            {
                importerNotification.defraimp_lastupdatedbydisplayname = lastStatusChange.Actor.DisplayName;
            }
        }
    }
}
