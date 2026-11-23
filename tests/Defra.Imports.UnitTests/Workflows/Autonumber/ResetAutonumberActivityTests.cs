namespace Defra.Imports.UnitTests.Workflows.Autonumber
{
    using Defra.Imports.Workflows.Autonumber;

    public sealed class ResetAutonumberActivityTests : AutonumberActivityTests<ResetAutonumber>
    {
        protected override int ExpectedNumber => 0;

        protected override string ExpectedLogTag => "ResetAutonumber";
    }
}
