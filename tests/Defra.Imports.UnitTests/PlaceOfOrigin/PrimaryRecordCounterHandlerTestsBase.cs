namespace Defra.Imports.UnitTests.PlaceOfOrigin
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Xunit;

    // The two plug-ins that count by a primary record are registered for Create and Delete as well as Update.
    public abstract class PrimaryRecordCounterHandlerTestsBase : CounterManagerHandlerTestsBase
    {
        [Fact]
        public void Execute_Create_PassesNoBeforeImageToTheCounter()
        {
            this.Runtime.ForCreate(new defraimp_importapplication { Id = Guid.NewGuid() });

            this.CreateHandler(this.Runtime.CreateExecution()).Execute();

            var call = Assert.Single(this.Counter.Calls);
            Assert.Null(call.Before);
            Assert.NotNull(call.After);
        }

        [Fact]
        public void Execute_Delete_PassesNoAfterImageToTheCounter()
        {
            this.Runtime.ForDelete(new defraimp_importapplication { Id = Guid.NewGuid() });

            this.CreateHandler(this.Runtime.CreateExecution()).Execute();

            var call = Assert.Single(this.Counter.Calls);
            Assert.NotNull(call.Before);
            Assert.Null(call.After);
        }

        [Fact]
        public void Execute_CreateWithoutAPostImage_Throws()
        {
            this.Runtime.ForCreate(new defraimp_importapplication { Id = Guid.NewGuid() });
            this.Runtime.PostImages.Clear();

            Assert.Throws<InvalidOperationException>(() => this.CreateHandler(this.Runtime.CreateExecution()).Execute());
            Assert.Empty(this.Counter.Calls);
        }

        [Fact]
        public void Execute_DeleteWithoutAPreImage_Throws()
        {
            this.Runtime.ForDelete(new defraimp_importapplication { Id = Guid.NewGuid() });
            this.Runtime.PreImages.Clear();

            Assert.Throws<InvalidOperationException>(() => this.CreateHandler(this.Runtime.CreateExecution()).Execute());
            Assert.Empty(this.Counter.Calls);
        }

        [Fact]
        public void Execute_DeleteWithAnEntityTarget_Throws()
        {
            var before = new defraimp_importapplication { Id = Guid.NewGuid() };
            this.Runtime.ForDelete(before);
            this.Runtime.InputParameters["Target"] = before;

            Assert.Throws<InvalidOperationException>(() => this.CreateHandler(this.Runtime.CreateExecution()).Execute());
            Assert.Empty(this.Counter.Calls);
        }
    }
}
