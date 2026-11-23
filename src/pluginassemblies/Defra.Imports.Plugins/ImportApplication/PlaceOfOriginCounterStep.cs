namespace Defra.Imports.Plugins.ImportApplication
{
    using System;
    using Defra.Imports.Dataverse.Extensions;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;
    using Defra.Imports.Infrastructure.Plugins;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Checks the registered steps of the plug-ins that keep the counters of a place of origin, and projects their
    /// images. The handlers of those plug-ins share it, because their steps and images have the same form.
    /// </summary>
    internal static class PlaceOfOriginCounterStep
    {
        private const string PreImageName = "PreImage";
        private const string PostImageName = "PostImage";

        /// <summary>
        /// Checks that the step is one of the registered synchronous post-operation Create, Update or Delete steps of
        /// defraimp_importapplication, with the Target and images of that step.
        /// </summary>
        /// <param name="context">The plug-in execution context.</param>
        internal static void ValidateCreateUpdateOrDelete(IPluginExecutionContext context)
        {
            // A mismatch with the registered step is a configuration error, so it fails loudly.
            var isCreate = string.Equals(context.MessageName, PluginMessages.Create, StringComparison.OrdinalIgnoreCase);
            var isUpdate = string.Equals(context.MessageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase);
            var isDelete = string.Equals(context.MessageName, PluginMessages.Delete, StringComparison.OrdinalIgnoreCase);
            if (context.PrimaryEntityName != defraimp_importapplication.EntityLogicalName
                || context.Stage != PluginStages.PostOperation
                || context.Mode != PluginModes.Synchronous
                || !(isCreate || isUpdate || isDelete)
                || !HasTarget(context, isDelete ? typeof(EntityReference) : typeof(Entity))
                || !HasImages(context, hasPreImage: isUpdate || isDelete, hasPostImage: isCreate || isUpdate))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous post-operation import application Create (with a PostImage), Update (with a PreImage and a PostImage) or Delete (with a PreImage), with a Target.");
            }
        }

        /// <summary>
        /// Checks that the step is the registered synchronous post-operation Update step of defraimp_importapplication,
        /// with a Target and both images.
        /// </summary>
        /// <param name="context">The plug-in execution context.</param>
        internal static void ValidateUpdate(IPluginExecutionContext context)
        {
            if (context.PrimaryEntityName != defraimp_importapplication.EntityLogicalName
                || context.Stage != PluginStages.PostOperation
                || context.Mode != PluginModes.Synchronous
                || !string.Equals(context.MessageName, PluginMessages.Update, StringComparison.OrdinalIgnoreCase)
                || !HasTarget(context, typeof(Entity))
                || !HasImages(context, hasPreImage: true, hasPostImage: true))
            {
                throw new InvalidOperationException(
                    "This plug-in requires a synchronous post-operation import application Update with a Target, a PreImage and a PostImage.");
            }
        }

        /// <summary>
        /// Projects the pre-image, if the step has one. ToEntity copies the image, and the projection then takes only
        /// the values that the counters need.
        /// </summary>
        /// <param name="context">The plug-in execution context.</param>
        /// <returns>The projection, or null if the step has no pre-image.</returns>
        internal static PlaceOfOriginCountingContext Before(IPluginExecutionContext context)
        {
            return context.PreEntityImages.Contains(PreImageName)
                ? context.PreEntityImages[PreImageName].ToEntity<defraimp_importapplication>().ToPlaceOfOriginCountingContext()
                : null;
        }

        /// <summary>
        /// Projects the post-image, if the step has one. ToEntity copies the image, and the projection then takes only
        /// the values that the counters need.
        /// </summary>
        /// <param name="context">The plug-in execution context.</param>
        /// <returns>The projection, or null if the step has no post-image.</returns>
        internal static PlaceOfOriginCountingContext After(IPluginExecutionContext context)
        {
            return context.PostEntityImages.Contains(PostImageName)
                ? context.PostEntityImages[PostImageName].ToEntity<defraimp_importapplication>().ToPlaceOfOriginCountingContext()
                : null;
        }

        private static bool HasTarget(IPluginExecutionContext context, Type targetType)
        {
            return context.InputParameters.TryGetValue(PluginInputParameters.Target, out var target)
                && target != null
                && targetType.IsInstanceOfType(target);
        }

        private static bool HasImages(IPluginExecutionContext context, bool hasPreImage, bool hasPostImage)
        {
            return (!hasPreImage || context.PreEntityImages.Contains(PreImageName))
                && (!hasPostImage || context.PostEntityImages.Contains(PostImageName));
        }
    }
}
