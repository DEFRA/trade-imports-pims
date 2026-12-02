namespace Defra.Imports.UnitTests.Plugins.Itahc
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.Itahc;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Xunit;

    // Characterises PopulateIntegrationFormattedValues through the plug-in, so that the same tests run before and after
    // its migration. The plug-in reads and writes nothing in Dataverse: it sets defraimp_commodityidtypes on its
    // pre-operation Target, so the Target is the only thing to observe, together with the trace.
    public sealed class PopulateIntegrationFormattedValuesTests : PluginTestBase<PopulateIntegrationFormattedValues>
    {
        private const string PreImageName = "PreImage";
        private const string ErrorText = "Error extracting and formatting id types. View the tracing service for more details";
        private const string BovineComplements = "{'CommodityComplement':{'CommodityCode':'0102','ComplementID':'239300','SpeciesType':'domestique','SpeciesModel':'10998','Species':[{'SpeciesID':'10537542','SpeciesNomination':'Bos taurus'}]}}";
        private const string CatsAndDogsComplements = "{'CommodityComplement':{'CommodityCode':'01061900','ComplementID':'231547','SpeciesClass':'Carnivora','SpeciesModel':'10912','Species':[{'SpeciesID':'10476331','SpeciesNomination':'Felis catus'},{'SpeciesID':'10476330','SpeciesNomination':'Canis familiaris'}]}}";

        private static readonly string Break = Environment.NewLine + Environment.NewLine;

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        public void Execute_WithSeveralParameterSets_FormatsEachSetOnItsOwnLineWithTheDefaultSpeciesName(string message)
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = BovineComplements,
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("official_ident", "UK123456"), Param("numpassportemp", string.Empty), Param("bovex_state", string.Empty)), Set(Param("official_ident", "UK234567"), Param("numpassportemp", string.Empty), Param("bovex_state", string.Empty))),
                defraimp_SpeciesNomination = "Bos taurus",
            };
            this.ForPreOperation(message, target);

            this.Execute();

            Assert.Equal(
                "SpeciesName: Bos taurus; official_ident: UK123456; numpassportemp: ; bovex_state: ; " + Break
                + "SpeciesName: Bos taurus; official_ident: UK234567; numpassportemp: ; bovex_state: ; " + Break,
                target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WithSeveralSpecies_NamesEachSetAfterTheSpeciesThatItReferences()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = CatsAndDogsComplements,
                defraimp_IdentificationOfAnimalsText = Sets(
                    Set(Param("complement", "231547"), Param("species", "10476331"), Param("identsystem", "microchip"), Param("identnumber", "123"), Param("sexinfo", "female")),
                    Set(Param("complement", "231547"), Param("species", "10476330"), Param("identsystem", "microchip"), Param("identnumber", "456"), Param("sexinfo", "female"))),
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal(
                "SpeciesName: Felis catus; microchip: 123; sexinfo: female; " + Break
                + "SpeciesName: Canis familiaris; microchip: 456; sexinfo: female; " + Break,
                target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WithASingleParameterSet_FormatsOneLineWithNoLineBreaks()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = BovineComplements,
                defraimp_IdentificationOfAnimalsText = "{'IdentificationParameterSet':" + Set(Param("official_ident", "2344"), Param("age", "2")) + "}",
                defraimp_SpeciesNomination = "Sus scrofa domesticus",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Sus scrofa domesticus; official_ident: 2344; age: 2; ", target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WhenTheSpeciesIsNotInTheComplements_UsesTheDefaultSpeciesName()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = CatsAndDogsComplements,
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("species", "999"), Param("age", "1"))),
                defraimp_SpeciesNomination = "Default species",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Default species; age: 1; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WhenTheSpeciesHasNoNomination_UsesTheDefaultSpeciesName()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = "{'CommodityComplement':{'ComplementID':'1','Species':[{'SpeciesID':'7','SpeciesNomination':''}]}}",
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("species", "7"))),
                defraimp_SpeciesNomination = "Default species",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Default species; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_TrimsKeysDataAndSpeciesIdentifiers()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = CatsAndDogsComplements,
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param(" species ", " 10476331 "), Param(" identsystem ", " microchip "), Param(" identnumber ", " 123 "), Param(" age ", " 6 MONTHS "))),
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Felis catus; microchip: 123; age: 6 MONTHS; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WithNoSpeciesParameterAndNoDefault_InjectsAnEmptySpeciesName()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("official_ident", "UK1"))),
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: ; official_ident: UK1; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WithAnEmptyParameterList_InjectsOnlyTheSpeciesName()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = "{'IdentificationParameterSet':{'IdentificationParameter':[]}}",
                defraimp_SpeciesNomination = "Bos taurus",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Bos taurus; ", target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WithAnEmptyListOfSets_SetsAnEmptyString()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = "{'IdentificationParameterSet':[]}",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.True(target.Contains(defraimp_itahc.Fields.defraimp_CommodityIdTypes));
            Assert.Equal(string.Empty, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WhenOnlyTheTargetHoldsTheTexts_IgnoresThePreImage()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("age", "1"))),
                defraimp_SpeciesNomination = "From target",
            };
            this.ForPreOperation("Update", target, new defraimp_itahc { defraimp_SpeciesNomination = "From image", defraimp_IdentificationOfAnimalsText = Sets(Set(Param("age", "2"))) });

            this.Execute();

            Assert.Equal("SpeciesName: From target; age: 1; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_OnAnUpdateWithoutASpeciesNomination_UsesThePreImagesNomination()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("official_ident", "2344"), Param("age", "2"))),
            };
            this.ForPreOperation("Update", target, new defraimp_itahc { defraimp_SpeciesNomination = "Sus scrofa domesticus" });

            this.Execute();

            Assert.Equal("SpeciesName: Sus scrofa domesticus; official_ident: 2344; age: 2; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_OnAnUpdateWithoutComplements_UsesThePreImagesComplements()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("species", "10476331"), Param("age", "1"))),
            };
            this.ForPreOperation("Update", target, new defraimp_itahc { defraimp_CommodityComplementsText = CatsAndDogsComplements });

            this.Execute();

            Assert.Equal("SpeciesName: Felis catus; age: 1; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_OnAnUpdateWithoutIdentificationOfAnimals_UsesThePreImagesIdentificationOfAnimals()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = CatsAndDogsComplements,
            };
            this.ForPreOperation("Update", target, new defraimp_itahc { defraimp_IdentificationOfAnimalsText = Sets(Set(Param("species", "10476330"), Param("age", "1"))) });

            this.Execute();

            Assert.Equal("SpeciesName: Canis familiaris; age: 1; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_OnAnUpdateWhoseMessageNameIsInUpperCase_StillUsesThePreImage()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("age", "1"))),
            };
            this.ForPreOperation("UPDATE", target, new defraimp_itahc { defraimp_SpeciesNomination = "From image" });

            this.Execute();

            Assert.Equal("SpeciesName: From image; age: 1; " + Break, target.defraimp_CommodityIdTypes);
        }

        [Fact]
        public void Execute_WithNoIdentificationOfAnimals_LeavesTheTargetUnchanged()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = BovineComplements,
                defraimp_CommodityIdTypes = "Existing",
            };
            var before = target.Attributes.Keys.ToList();
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("Existing", target.defraimp_CommodityIdTypes);
            Assert.Equal(before, target.Attributes.Keys.ToList());
            Assert.Empty(this.PluginTraces());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithNoTexts_SetsNothingAndReadsAndWritesNothing()
        {
            var target = new defraimp_itahc { defraimp_name = "ITAHC" };
            this.ForPreOperation("Update", target, new defraimp_itahc());

            this.Execute();

            Assert.False(target.Contains(defraimp_itahc.Fields.defraimp_CommodityIdTypes));
            Assert.Empty(this.PluginTraces());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WhenFormatting_ChangesOnlyTheCommodityIdTypesOfTheTargetAndReadsAndWritesNothing()
        {
            var target = new defraimp_itahc
            {
                defraimp_name = "ITAHC",
                defraimp_IdentificationOfAnimalsText = Sets(Set(Param("age", "1"))),
            };
            var preImage = new defraimp_itahc { defraimp_SpeciesNomination = "From image" };
            var before = target.Attributes.Keys.ToList();
            this.ForPreOperation("Update", target, preImage);

            this.Execute();

            Assert.Equal(
                before.Concat(new[] { defraimp_itahc.Fields.defraimp_CommodityIdTypes }).OrderBy(key => key, StringComparer.Ordinal),
                target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal("ITAHC", target.defraimp_name);
            Assert.Equal(new[] { defraimp_itahc.Fields.defraimp_SpeciesNomination }, preImage.Attributes.Keys.ToArray());
            Assert.Empty(this.PluginTraces());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithALateBoundTarget_SetsTheValueOnTheTarget()
        {
            // ToEntity shares the Target's attributes, so the value reaches a late-bound Target as well.
            var target = new Entity(defraimp_itahc.EntityLogicalName, Guid.NewGuid());
            target[defraimp_itahc.Fields.defraimp_IdentificationOfAnimalsText] = Sets(Set(Param("age", "1")));
            target[defraimp_itahc.Fields.defraimp_SpeciesNomination] = "Bos taurus";
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Bos taurus; age: 1; " + Break, target[defraimp_itahc.Fields.defraimp_CommodityIdTypes]);
        }

        [Fact]
        public void Execute_WithAMalformedIdentificationOfAnimals_SetsTheErrorTextAndTracesTheFailure()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = "not json",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIdTypes);
            var trace = Assert.Single(this.PluginTraces());
            Assert.Contains(": PopulateIntegrationFormattedValues: Error: ", trace);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAMalformedCommodityComplementsAndNoIdentificationOfAnimals_StillSetsTheErrorText()
        {
            var target = new defraimp_itahc
            {
                defraimp_CommodityComplementsText = "not json",
            };
            this.ForPreOperation("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIdTypes);
            Assert.Single(this.PluginTraces());
        }

        [Fact]
        public void Execute_OnAnUpdateThatFails_ReplacesAnExistingValueWithTheErrorText()
        {
            var target = new defraimp_itahc
            {
                defraimp_IdentificationOfAnimalsText = "not json",
                defraimp_CommodityIdTypes = "Existing",
            };
            this.ForPreOperation("Update", target, new defraimp_itahc());

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIdTypes);
        }

        private static string Param(string key, string data)
        {
            return "{'Key':'" + key + "','Data':'" + data + "'}";
        }

        private static string Set(params string[] parameters)
        {
            return "{'IdentificationParameter':[" + string.Join(",", parameters) + "]}";
        }

        private static string Sets(params string[] sets)
        {
            return "{'IdentificationParameterSet':[" + string.Join(",", sets) + "]}";
        }

        // Step-contract cases: added with the migration, which introduced the check. The legacy plug-in ran in any step.
        [Fact]
        public void Execute_WhenTheTargetIsMissing_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            this.Runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous).WithoutTarget();

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_UnsupportedMessage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            this.ForPreOperation("Delete", new defraimp_itahc());

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_PostOperationStage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            this.Runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, PluginStages.PostOperation, PluginModes.Synchronous).WithTarget(new defraimp_itahc());

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_UpdateWithoutThePreImage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            this.Runtime.ForStep("Update", defraimp_itahc.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous).WithTarget(new defraimp_itahc());

            this.AssertExecuteFailsWithoutCallingService();
        }

        // The traces that the plug-in itself writes. The host adds traces of its own around a migrated plug-in, which are
        // incidental, so they are left out.
        private List<string> PluginTraces()
        {
            return this.Runtime.Tracing.Messages.Where(message => message.Contains(": PopulateIntegrationFormattedValues: ")).ToList();
        }

        private void ForPreOperation(string message, Entity target, Entity preImage = null)
        {
            this.Runtime.ForStep(message, defraimp_itahc.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous).WithTarget(target);
            if (preImage != null)
            {
                this.Runtime.WithPreImage(PreImageName, preImage);
            }
            else if (string.Equals(message, "Update", StringComparison.OrdinalIgnoreCase))
            {
                this.Runtime.WithPreImage(PreImageName, new defraimp_itahc());
            }
        }
    }
}
