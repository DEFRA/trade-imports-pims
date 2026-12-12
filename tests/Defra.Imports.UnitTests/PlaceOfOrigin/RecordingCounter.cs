namespace Defra.Imports.UnitTests.PlaceOfOrigin
{
    using System.Collections.Generic;
    using Defra.Imports.Application.PlaceOfOrigin;
    using Defra.Imports.Dataverse.Projections;

    // Stands in for the three application services that the counter manager handlers call. They have one method of the
    // same shape, so one recording fake serves every handler test.
    internal sealed class RecordingCounter : IPrimaryItahcCounter, IPrimaryImporterNotificationCounter, IInspectionsSinceLastCheckCounter
    {
        public List<(PlaceOfOriginCountingContext Before, PlaceOfOriginCountingContext After)> Calls { get; } =
            new List<(PlaceOfOriginCountingContext, PlaceOfOriginCountingContext)>();

        public void Count(PlaceOfOriginCountingContext before, PlaceOfOriginCountingContext after)
        {
            this.Calls.Add((before, after));
        }
    }
}
