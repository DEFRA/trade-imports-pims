namespace Defra.Imports.Dataverse.Extensions
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Extensions for the importer notification entity.
    /// </summary>
    public static class ImporterNotificationExtensions
    {
        /// <summary>
        /// Projects an importer notification onto the values needed to flag it. The notification is not modified. An
        /// attribute that the notification does not hold, such as one that a Create did not supply, is projected as null.
        /// </summary>
        /// <param name="notification">The importer notification.</param>
        /// <returns>The context holding a reference to the notification, its name and the names of its economic operators.</returns>
        public static CreateNotificationWatchFlagsContext ToCreateWatchFlagsContext(this defraimp_ImporterNotification notification)
        {
            if (notification == null)
            {
                throw new ArgumentNullException(nameof(notification));
            }

            return new CreateNotificationWatchFlagsContext(
                notification.ToEntityReference(),
                notification.defraimp_Name,
                notification.defraimp_consignorcompanyname,
                notification.defraimp_placeofdestinationcompanyname,
                notification.defraimp_importercompanyname,
                notification.defraimp_transportercompanyname);
        }

        /// <summary>
        /// Projects an importer notification, and its pre-image if the step has one, onto the JSON that is formatted.
        /// Neither entity is modified. Each JSON attribute is taken from the notification if it holds the attribute,
        /// even with a null value, and otherwise from the pre-image. Without a pre-image, an absent attribute is empty.
        /// </summary>
        /// <param name="notification">The importer notification, normally the Target.</param>
        /// <param name="preImage">The pre-image of an Update, or null.</param>
        /// <returns>The context holding the commodity complements JSON and the identification of animals JSON.</returns>
        public static FormatIdentificationContext ToFormatIdentificationContext(
            this defraimp_ImporterNotification notification,
            defraimp_ImporterNotification preImage)
        {
            if (notification == null)
            {
                throw new ArgumentNullException(nameof(notification));
            }

            return new FormatIdentificationContext(
                ValueFromNotificationOrPreImage(notification, preImage, defraimp_ImporterNotification.Fields.defraimp_CommodityComplementsText),
                ValueFromNotificationOrPreImage(notification, preImage, defraimp_ImporterNotification.Fields.defraimp_IdentificationOfAnimalsText),
                notification.Contains(defraimp_ImporterNotification.Fields.defraimp_CommodityComplementsText));
        }

        private static string ValueFromNotificationOrPreImage(defraimp_ImporterNotification notification, defraimp_ImporterNotification preImage, string attribute)
        {
            var imageValue = preImage != null ? preImage.GetAttributeValue<string>(attribute) : string.Empty;
            return notification.Contains(attribute) ? notification.GetAttributeValue<string>(attribute) : imageValue;
        }
    }
}
