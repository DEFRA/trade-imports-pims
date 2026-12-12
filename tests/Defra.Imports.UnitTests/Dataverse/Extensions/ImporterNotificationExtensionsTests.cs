namespace Defra.Imports.UnitTests.Dataverse.Extensions
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Extensions;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Xunit;

    public sealed class ImporterNotificationExtensionsTests
    {
        [Fact]
        public void ToCreateWatchFlagsContext_NullNotification_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => ((defraimp_ImporterNotification)null).ToCreateWatchFlagsContext());
        }

        [Fact]
        public void ToCreateWatchFlagsContext_Notification_ProjectsTheReferenceNameAndEachCompanyName()
        {
            var notification = new defraimp_ImporterNotification
            {
                Id = Guid.NewGuid(),
                defraimp_Name = "Notification",
                defraimp_consignorcompanyname = "consignor",
                defraimp_placeofdestinationcompanyname = "destination",
                defraimp_importercompanyname = "importer",
                defraimp_transportercompanyname = "transporter",
            };

            var context = notification.ToCreateWatchFlagsContext();

            Assert.Equal(notification.Id, context.Notification.Id);
            Assert.Equal(defraimp_ImporterNotification.EntityLogicalName, context.Notification.LogicalName);
            Assert.Equal("Notification", context.Name);
            Assert.Equal("consignor", context.Consignor);
            Assert.Equal("destination", context.PlaceOfDestination);
            Assert.Equal("importer", context.Importer);
            Assert.Equal("transporter", context.Transporter);
        }

        [Fact]
        public void ToCreateWatchFlagsContext_NotificationWithoutTheAttributesSupplied_ProjectsNulls()
        {
            var context = new defraimp_ImporterNotification { Id = Guid.NewGuid() }.ToCreateWatchFlagsContext();

            Assert.Null(context.Name);
            Assert.Null(context.Consignor);
            Assert.Null(context.PlaceOfDestination);
            Assert.Null(context.Importer);
            Assert.Null(context.Transporter);
        }

        [Fact]
        public void ToCreateWatchFlagsContext_NotificationWithSomeAttributesSupplied_ProjectsTheRestAsNull()
        {
            var context = new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_importercompanyname = "importer" }.ToCreateWatchFlagsContext();

            Assert.Equal("importer", context.Importer);
            Assert.Null(context.Name);
            Assert.Null(context.Transporter);
        }

        [Fact]
        public void ToCreateWatchFlagsContext_Notification_DoesNotModifyTheNotification()
        {
            var notification = new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_Name = "Notification", defraimp_importercompanyname = "importer" };
            var attributes = notification.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);

            notification.ToCreateWatchFlagsContext();

            Assert.Equal(attributes, notification.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value));
        }

        [Fact]
        public void ToFormatIdentificationContext_NullNotification_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => ((defraimp_ImporterNotification)null).ToFormatIdentificationContext(null));
        }

        [Fact]
        public void ToFormatIdentificationContext_NotificationHoldingBothTexts_ProjectsThemAndIgnoresThePreImage()
        {
            var notification = new defraimp_ImporterNotification { defraimp_CommodityComplementsText = "complements", defraimp_IdentificationOfAnimalsText = "identification" };
            var preImage = new defraimp_ImporterNotification { defraimp_CommodityComplementsText = "old complements", defraimp_IdentificationOfAnimalsText = "old identification" };

            var context = notification.ToFormatIdentificationContext(preImage);

            Assert.Equal("complements", context.CommodityComplementsJson);
            Assert.Equal("identification", context.IdentificationJson);
            Assert.True(context.HoldsCommodityComplements);
        }

        [Fact]
        public void ToFormatIdentificationContext_NotificationLackingTheTexts_ProjectsThoseOfThePreImage()
        {
            var preImage = new defraimp_ImporterNotification { defraimp_CommodityComplementsText = "old complements", defraimp_IdentificationOfAnimalsText = "old identification" };

            var context = new defraimp_ImporterNotification().ToFormatIdentificationContext(preImage);

            Assert.Equal("old complements", context.CommodityComplementsJson);
            Assert.Equal("old identification", context.IdentificationJson);
            Assert.False(context.HoldsCommodityComplements);
        }

        [Fact]
        public void ToFormatIdentificationContext_NotificationHoldingNullTexts_DoesNotFallBackToThePreImage()
        {
            var notification = new defraimp_ImporterNotification();
            notification.Attributes[defraimp_ImporterNotification.Fields.defraimp_CommodityComplementsText] = null;
            notification.Attributes[defraimp_ImporterNotification.Fields.defraimp_IdentificationOfAnimalsText] = null;
            var preImage = new defraimp_ImporterNotification { defraimp_CommodityComplementsText = "old complements", defraimp_IdentificationOfAnimalsText = "old identification" };

            var context = notification.ToFormatIdentificationContext(preImage);

            Assert.Null(context.CommodityComplementsJson);
            Assert.Null(context.IdentificationJson);
            Assert.True(context.HoldsCommodityComplements);
        }

        [Fact]
        public void ToFormatIdentificationContext_NoPreImageAndNoTexts_ProjectsEmptyTexts()
        {
            var context = new defraimp_ImporterNotification().ToFormatIdentificationContext(null);

            Assert.Equal(string.Empty, context.CommodityComplementsJson);
            Assert.Equal(string.Empty, context.IdentificationJson);
            Assert.False(context.HoldsCommodityComplements);
        }

        [Fact]
        public void ToFormatIdentificationContext_PreImageLackingTheTexts_ProjectsNulls()
        {
            var context = new defraimp_ImporterNotification().ToFormatIdentificationContext(new defraimp_ImporterNotification());

            Assert.Null(context.CommodityComplementsJson);
            Assert.Null(context.IdentificationJson);
        }

        [Fact]
        public void ToFormatIdentificationContext_Notification_DoesNotModifyTheNotificationOrThePreImage()
        {
            var notification = new defraimp_ImporterNotification { defraimp_IdentificationOfAnimalsText = "identification" };
            var preImage = new defraimp_ImporterNotification { defraimp_CommodityComplementsText = "old complements" };
            var notificationAttributes = notification.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);
            var preImageAttributes = preImage.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value);

            notification.ToFormatIdentificationContext(preImage);

            Assert.Equal(notificationAttributes, notification.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value));
            Assert.Equal(preImageAttributes, preImage.Attributes.ToDictionary(pair => pair.Key, pair => pair.Value));
        }

        [Fact]
        public void CreateNotificationWatchFlagsContext_NullReference_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CreateNotificationWatchFlagsContext(null, "name", null, null, null, null));
        }
    }
}
