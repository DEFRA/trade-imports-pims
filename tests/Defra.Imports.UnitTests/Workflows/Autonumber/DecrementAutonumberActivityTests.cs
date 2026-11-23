namespace Defra.Imports.UnitTests.Workflows.Autonumber
{
    using Defra.Imports.Workflows.Autonumber;

    public sealed class DecrementAutonumberActivityTests : AutonumberActivityTests<DecrementAutonumber>
    {
        protected override int ExpectedNumber => 4;
    }
}
