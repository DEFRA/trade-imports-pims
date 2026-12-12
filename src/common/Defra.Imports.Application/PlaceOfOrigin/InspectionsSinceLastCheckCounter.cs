namespace Defra.Imports.Application.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Application.InspectionRequirements;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Projections;

    /// <summary>
    /// Sets the count of applications since the last inspection of a place of origin to zero when an application that
    /// was inspected moves to completion, and counts one more or one fewer as an application that was not inspected
    /// moves to completion or back.
    /// </summary>
    public sealed class InspectionsSinceLastCheckCounter : IInspectionsSinceLastCheckCounter
    {
        private readonly PlaceOfOriginCounters counters;

        /// <summary>Initializes a new instance of the <see cref="InspectionsSinceLastCheckCounter"/> class.</summary>
        /// <param name="counters">The place of origin counters.</param>
        public InspectionsSinceLastCheckCounter(PlaceOfOriginCounters counters)
        {
            this.counters = counters ?? throw new ArgumentNullException(nameof(counters));
        }

        /// <inheritdoc/>
        public void Count(PlaceOfOriginCountingContext before, PlaceOfOriginCountingContext after)
        {
            var oldPlace = this.FindPlace(before);
            var newPlace = this.FindPlace(after);

            // Both images need a place of origin, and the count is that of the place after the change.
            if (oldPlace == null || newPlace == null)
            {
                return;
            }

            var outcome = after.InspectionOutcome;
            if (before.MoveToCompletion == false && after.MoveToCompletion == true)
            {
                if (outcome == defraimp_importapplication_defraimp_inspectionoutcome.Satisfactory
                    || outcome == defraimp_importapplication_defraimp_inspectionoutcome.Unsatisfactory)
                {
                    // A check has happened.
                    this.counters.SetNumberOfRecordsSinceLastCheckValue(newPlace.Id, 0);
                }
                else if (outcome == defraimp_importapplication_defraimp_inspectionoutcome.AwaitingResultofChecks
                    || outcome == defraimp_importapplication_defraimp_inspectionoutcome.NotVisited
                    || outcome == null)
                {
                    this.counters.IncrementNumberOfRecordsSinceLastCheck(newPlace.Id);
                }
            }
            else if (before.MoveToCompletion == true && after.MoveToCompletion == false)
            {
                // Going back a step removes the application from the count, but only if no check had been made.
                if (outcome == defraimp_importapplication_defraimp_inspectionoutcome.AwaitingResultofChecks || outcome == null)
                {
                    this.counters.DecrementNumberOfRecordsSinceLastCheck(newPlace.Id);
                }
            }
        }

        private defraimp_placeoforigin FindPlace(PlaceOfOriginCountingContext application)
        {
            return application?.PlaceOfOriginId != null ? this.counters.Find(application.PlaceOfOriginId.Value) : null;
        }
    }
}
