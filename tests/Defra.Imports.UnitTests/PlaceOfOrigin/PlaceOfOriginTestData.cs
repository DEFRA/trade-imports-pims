namespace Defra.Imports.UnitTests.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;

    // Builders for the records, and the registered steps, that the place of origin counter managers work on.
    internal static class PlaceOfOriginTestData
    {
        public const string PreImageName = "PreImage";
        public const string PostImageName = "PostImage";
        public const string ConfigurationParameterTable = "defraexp_configurationparameter";
        public const string PlaceOfOriginTable = "defraimp_placeoforigin";

        private const int PostOperationStage = 40;
        private const int SynchronousMode = 0;

        public static defraimp_placeoforigin Place(int? healthCertificateCounter = null, int? recordsSinceLastCheck = null)
        {
            return new defraimp_placeoforigin
            {
                defraimp_placeoforiginId = Guid.NewGuid(),
                defraimp_NumberofApplications = healthCertificateCounter,
                defraimp_numberofapplicationssincelastinspection = recordsSinceLastCheck,
            };
        }

        public static EntityReference PlaceReference(Guid id)
        {
            return new EntityReference(defraimp_placeoforigin.EntityLogicalName, id);
        }

        // Describes one of the registered steps of the counter managers: a synchronous, post-operation step of an import
        // application. Depth 1 is what the managers act on; Dataverse supplies a higher depth to a step that another
        // plug-in triggered.
        public static PluginRuntime ForRegisteredStep(this PluginRuntime runtime, string message, object target, int depth = 1)
        {
            runtime.Context.SetupGet(context => context.Depth).Returns(depth);
            runtime.ForStep(message, defraimp_importapplication.EntityLogicalName, PostOperationStage, SynchronousMode);
            runtime.InputParameters["Target"] = target;
            return runtime;
        }

        // The Create step, which has a post-image only.
        public static PluginRuntime ForCreate(this PluginRuntime runtime, defraimp_importapplication after, int depth = 1)
        {
            return runtime.ForRegisteredStep("Create", new defraimp_importapplication { Id = after.Id }, depth).WithPostImage(PostImageName, after);
        }

        // The Update step, which has both images.
        public static PluginRuntime ForUpdate(this PluginRuntime runtime, Entity before, Entity after, int depth = 1)
        {
            return runtime
                .ForRegisteredStep("Update", new defraimp_importapplication { Id = after.Id }, depth)
                .WithPreImage(PreImageName, before)
                .WithPostImage(PostImageName, after);
        }

        // The Delete step, which has a pre-image only.
        public static PluginRuntime ForDelete(this PluginRuntime runtime, defraimp_importapplication before, int depth = 1)
        {
            return runtime
                .ForRegisteredStep("Delete", new EntityReference(defraimp_importapplication.EntityLogicalName, before.Id), depth)
                .WithPreImage(PreImageName, before);
        }
    }
}
