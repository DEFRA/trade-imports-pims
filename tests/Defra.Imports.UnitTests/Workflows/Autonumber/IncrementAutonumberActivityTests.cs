namespace Defra.Imports.UnitTests.Workflows.Autonumber
{
    using Defra.Imports.Workflows;

    public sealed class IncrementAutonumberActivityTests : AutonumberActivityTests<IncrementAutonumber>
    {
        protected override int ExpectedNumber => 6;
    }
}
