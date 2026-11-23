namespace Defra.Imports.UnitTests.Workflows.Autonumber
{
    using Defra.Imports.Workflows.Autonumber;

    public sealed class DecrementAutonumberActivityTests : AutonumberActivityTests<DecrementAutonumber>
    {
        protected override int ExpectedNumber => 4;

        // Suspected defect, preserved: the activity traces under the increment activity's name. Delete this
        // expectation when the defect is fixed.
        protected override string ExpectedLogTag => "IncrementAutonumber";
    }
}
