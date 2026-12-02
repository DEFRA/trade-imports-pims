namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.Plugins.ImporterNotification;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Xunit;

    // Characterises PopulateIdentificationFormatJson through the plug-in, so that the same tests run before and after
    // its migration. The plug-in never uses the organisation service, which is strict, so every test also proves that
    // nothing was read or written. The registered steps are pre-operation and synchronous: Create with no image, and
    // Update with a PreImage of the two JSON attributes.
    public sealed class PopulateIdentificationFormatJsonTests : PluginTestBase<PopulateIdentificationFormatJson>
    {
        private const string ErrorText = "Error extracting and formatting id types. View the tracing service for more details";

        private const string DogComplements = "[{'commodityID':'01061900','commodityDescription':'Dogs','complementID':106400,'complementName':'Canis familiaris','speciesID':'22392','speciesName':'Canis familiaris','speciesType':'2','speciesClassName':'Carnivora','speciesClass':'106400','speciesNomination':'Canis familiaris','speciesCommonName':'Dogs'}]";

        private const string TwoDogIdentifiers = "[{'complementID':106400,'speciesID':'22392','keyDataPair':[{'key':'imp_number_animal','data':'2'}],'identifiers':[{'speciesNumber':1,'data':{'microchip':'jfsjhd28745837','passport':'83453889'}},{'speciesNumber':2,'data':{'microchip':'jgkjdg738567389','passport':'836783'}}]}]";

        private static readonly string NewLine = Environment.NewLine;

        private readonly Guid notificationId = Guid.NewGuid();

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        public void Execute_WithCommodityComplements_WritesTheFormattedText(string message)
        {
            var target = this.Notification(commodityComplements: DogComplements);
            this.ForStep(message, target);

            this.Execute();

            var expected = "CommodityID: 01061900" + NewLine
                + "Commodity Description: Dogs" + NewLine
                + "Complement ID: 106400" + NewLine
                + "Complement Name: Canis familiaris" + NewLine
                + "SpeciesID: 22392" + NewLine
                + "Species Name: Canis familiaris" + NewLine
                + "Species Type: 2" + NewLine
                + "Species Class Name: Carnivora" + NewLine
                + "Species Class: 106400" + NewLine
                + "Species Nomination: Canis familiaris" + NewLine
                + "Species Common Name: Dogs" + NewLine
                + NewLine + "-------------" + NewLine;
            Assert.Equal(expected, target.defraimp_FormattedCommodityComplementsText);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithSeveralCommodityComplements_FormatsEachInOrder()
        {
            var target = this.Notification(commodityComplements: "[{'commodityID':'A','complementID':1},{'commodityID':'B','complementID':2}]");
            this.ForStep("Create", target);

            this.Execute();

            var expected = ComplementText("A", 1) + ComplementText("B", 2);
            Assert.Equal(expected, target.defraimp_FormattedCommodityComplementsText);
        }

        [Fact]
        public void Execute_WithAnEmptyListOfCommodityComplements_WritesAnEmptyFormattedText()
        {
            var target = this.Notification(commodityComplements: "[]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(string.Empty, target.defraimp_FormattedCommodityComplementsText);
            Assert.True(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText));
        }

        [Fact]
        public void Execute_WithCommodityComplements_WritesNoIdentificationValues()
        {
            var target = this.Notification(commodityComplements: DogComplements);
            this.ForStep("Create", target);

            this.Execute();

            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_Weight));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Execute_WithNoCommodityComplementText_WritesNothing(string text)
        {
            var target = this.Notification(commodityComplements: text);
            var before = target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(before, target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithNeitherText_WritesNothing()
        {
            var target = this.Notification();
            var before = target.Attributes.Keys.ToList();
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(before, target.Attributes.Keys.ToList());
            Assert.Empty(this.Runtime.Tracing.Messages);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        public void Execute_WithIdentificationOfAnimals_WritesTheFormattedTextIdentifierTypesAndNumberOfAnimals(string message)
        {
            var target = this.Notification(DogComplements, TwoDogIdentifiers);
            this.ForStep(message, target);

            this.Execute();

            var expected = "ComplementID: 106400" + NewLine
                + "SpeciesID: 22392" + NewLine
                + NewLine
                + "imp_number_animal: 2" + NewLine
                + NewLine
                + "Identifiers:" + NewLine
                + "SpeciesName: Canis familiaris; Microchip: jfsjhd28745837; Passport: 83453889; " + NewLine
                + NewLine
                + "SpeciesName: Canis familiaris; Microchip: jgkjdg738567389; Passport: 836783; " + NewLine
                + NewLine
                + "-----------------" + NewLine
                + NewLine;
            var idTypes = "SpeciesName: Canis familiaris; Microchip: jfsjhd28745837; Passport: 83453889; " + NewLine + NewLine
                + "SpeciesName: Canis familiaris; Microchip: jgkjdg738567389; Passport: 836783; " + NewLine + NewLine;
            Assert.Equal(expected, target.defraimp_FormattedIdentificationofAnimalsText);
            Assert.Equal(idTypes, target.defraimp_CommodityIDTypes);
            Assert.Equal(2, target.defraimp_commoditiesnumberofanimals);
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAnyIdentifierFields_ListsThemInTheFixedOrder()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'speciesID':'9','identifiers':[{'speciesNumber':1,'data':{'tattoo':'T1','leg_ring':'L1','passport':'P1','microchip':'M1','horse_name':'H1'}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(
                "HorseName: H1; Microchip: M1; Passport: P1; leg_ring: L1; tattoo: T1; " + NewLine + NewLine,
                target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WithAnIdentifierThatHasNoValues_WritesOnlyTheSeparator()
        {
            var target = this.Notification(identification: "[{'complementID':1,'speciesID':'9','identifiers':[{'speciesNumber':1,'data':{}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(NewLine + NewLine, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WithNoIdentifiers_WritesEmptyIdentifierTypesAndTheFormattedText()
        {
            var target = this.Notification(
                "[{'commodityID':'05040000','complementID':6960,'speciesID':'13050','speciesNomination':'Equus spp.'}]",
                "[{'complementID':6960,'speciesID':'13050','keyDataPair':[{'key':'quantity','data':'1'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(string.Empty, target.defraimp_CommodityIDTypes);
            var expected = "ComplementID: 6960" + NewLine
                + "SpeciesID: 13050" + NewLine
                + NewLine
                + "quantity: 1" + NewLine
                + NewLine
                + "Identifiers:" + NewLine
                + "-----------------" + NewLine
                + NewLine;
            Assert.Equal(expected, target.defraimp_FormattedIdentificationofAnimalsText);
        }

        [Fact]
        public void Execute_WithNoKeyDataPairs_FormatsTheEntryWithoutThem()
        {
            var target = this.Notification(identification: "[{'complementID':5,'identifiers':[{'speciesNumber':1,'data':{'microchip':'M'}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            var expected = "ComplementID: 5" + NewLine
                + "SpeciesID: " + NewLine
                + NewLine
                + "Identifiers:" + NewLine
                + "Microchip: M; " + NewLine
                + NewLine
                + "-----------------" + NewLine
                + NewLine;
            Assert.Equal(expected, target.defraimp_FormattedIdentificationofAnimalsText);
        }

        [Fact]
        public void Execute_WithAnEmptyListOfIdentifications_WritesEmptyTexts()
        {
            var target = this.Notification(identification: "[]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(string.Empty, target.defraimp_FormattedIdentificationofAnimalsText);
            Assert.Equal(string.Empty, target.defraimp_CommodityIDTypes);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Execute_WithNoIdentificationText_WritesNothing(string text)
        {
            var target = this.Notification(identification: text);
            var before = target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(before, target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void Execute_WhenTheSpeciesIdMatchesAfterTrimming_UsesTheNominationOfTheComplement()
        {
            var target = this.Notification(
                "[{'complementID':1,'speciesID':' 22392 ','speciesNomination':'Canis familiaris'}]",
                "[{'complementID':1,'speciesID':'22392 ','identifiers':[{'speciesNumber':1,'data':{'microchip':'M'}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal("SpeciesName: Canis familiaris; Microchip: M; " + NewLine + NewLine, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WhenNoComplementMatchesTheSpeciesId_OmitsTheSpeciesName()
        {
            var target = this.Notification(
                "[{'complementID':1,'speciesID':'1','speciesNomination':'Other'}]",
                "[{'complementID':1,'speciesID':'2','identifiers':[{'speciesNumber':1,'data':{'microchip':'M'}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal("Microchip: M; " + NewLine + NewLine, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WithNoCommodityComplements_OmitsTheSpeciesName()
        {
            var target = this.Notification(identification: TwoDogIdentifiers);
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(
                "Microchip: jfsjhd28745837; Passport: 83453889; " + NewLine + NewLine
                + "Microchip: jgkjdg738567389; Passport: 836783; " + NewLine + NewLine,
                target.defraimp_CommodityIDTypes);
        }

        // Suspected defect pinned by this test: the species name, like the identifier types, is kept across entries, so
        // an entry without a species identifier inherits the species name of the one before it. Delete this test when
        // the behaviour is decided.
        [Fact]
        public void Execute_WhenAnEntryHasNoSpeciesId_ReusesTheSpeciesNameOfThePreviousEntry()
        {
            var target = this.Notification(
                "[{'complementID':1,'speciesID':'1','speciesNomination':'First'}]",
                "[{'complementID':1,'speciesID':'1','identifiers':[{'speciesNumber':1,'data':{'microchip':'A'}}]},{'complementID':2,'identifiers':[{'speciesNumber':1,'data':{'microchip':'B'}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(
                "SpeciesName: First; Microchip: A; " + NewLine + NewLine
                + "SpeciesName: First; Microchip: B; " + NewLine + NewLine,
                target.defraimp_CommodityIDTypes);
        }

        // Suspected defect pinned by this test: the identifier types accumulate across entries and the whole of them is
        // appended to each entry's text, so earlier identifiers are repeated. Delete this test when the behaviour is
        // decided.
        [Fact]
        public void Execute_WithSeveralEntries_RepeatsTheEarlierIdentifiersInTheLaterEntries()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'speciesID':'1','identifiers':[{'speciesNumber':1,'data':{'microchip':'A'}}]},{'complementID':2,'speciesID':'2','identifiers':[{'speciesNumber':1,'data':{'microchip':'B'}}]}]");
            this.ForStep("Create", target);

            this.Execute();

            var first = "Microchip: A; " + NewLine + NewLine;
            var second = "Microchip: B; " + NewLine + NewLine;
            var expected = "ComplementID: 1" + NewLine + "SpeciesID: 1" + NewLine + NewLine
                + "Identifiers:" + NewLine + first
                + "-----------------" + NewLine + NewLine
                + "ComplementID: 2" + NewLine + "SpeciesID: 2" + NewLine + NewLine
                + "Identifiers:" + NewLine + first + second
                + "-----------------" + NewLine + NewLine;
            Assert.Equal(expected, target.defraimp_FormattedIdentificationofAnimalsText);
            Assert.Equal(first + second, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WithAQuantity_SetsTheNumberOfAnimals()
        {
            var target = this.Notification(identification: "[{'complementID':1,'keyDataPair':[{'key':'quantity','data':' 3 '}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(3, target.defraimp_commoditiesnumberofanimals);
        }

        [Fact]
        public void Execute_WithSeveralNumbersOfAnimals_SumsThemAcrossTheEntriesIgnoringCase()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'keyDataPair':[{'key':'imp_number_animal','data':'2'}]},{'complementID':2,'keyDataPair':[{'key':'IMP_NUMBER_ANIMAL','data':' 4 '}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(6, target.defraimp_commoditiesnumberofanimals);
        }

        [Fact]
        public void Execute_WithBothAQuantityAndANumberOfAnimals_SetsTheNumberOfAnimals()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'keyDataPair':[{'key':'imp_number_animal','data':'2'},{'key':'quantity','data':'7'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(2, target.defraimp_commoditiesnumberofanimals);
        }

        [Fact]
        public void Execute_WithANumberOfAnimalsThatIsZero_KeepsTheQuantity()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'keyDataPair':[{'key':'quantity','data':'7'},{'key':'imp_number_animal','data':'0'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(7, target.defraimp_commoditiesnumberofanimals);
        }

        [Fact]
        public void Execute_WithOnlyANumberOfAnimalsThatIsZero_DoesNotSetTheNumberOfAnimals()
        {
            var target = this.Notification(identification: "[{'complementID':1,'keyDataPair':[{'key':'imp_number_animal','data':'0'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals));
        }

        [Fact]
        public void Execute_WithAnUnknownKey_ListsItAndSetsNeitherNumberNorWeight()
        {
            var target = this.Notification(identification: "[{'complementID':1,'keyDataPair':[{'key':'dummy','data':'2'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_Weight));
            Assert.Contains("dummy: 2" + NewLine, target.defraimp_FormattedIdentificationofAnimalsText);
        }

        [Fact]
        public void Execute_WithAWeight_SetsTheTrimmedWeightIgnoringCase()
        {
            var target = this.Notification(identification: "[{'complementID':1,'keyDataPair':[{'key':'IMP_Weight','data':' 12 kg '}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal("12 kg", target.defraimp_Weight);
            Assert.Contains("IMP_Weight:  12 kg " + NewLine, target.defraimp_FormattedIdentificationofAnimalsText);
        }

        [Fact]
        public void Execute_WithSeveralWeights_KeepsTheLast()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'keyDataPair':[{'key':'imp_weight','data':'1'}]},{'complementID':2,'keyDataPair':[{'key':'imp_weight','data':'2'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal("2", target.defraimp_Weight);
        }

        [Fact]
        public void Execute_WithBothTexts_ChangesOnlyTheFormattedAttributes()
        {
            var target = this.Notification(DogComplements, TwoDogIdentifiers);
            target.defraimp_Name = "Notification";
            var before = target.Attributes.Keys.ToList();
            this.ForStep("Create", target);

            this.Execute();

            var added = new[]
            {
                defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText,
                defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText,
                defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes,
                defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals,
            };
            Assert.Equal(
                before.Concat(added).OrderBy(key => key, StringComparer.Ordinal),
                target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal(DogComplements, target.defraimp_CommodityComplementsText);
            Assert.Equal(TwoDogIdentifiers, target.defraimp_IdentificationOfAnimalsText);
            Assert.Equal("Notification", target.defraimp_Name);
        }

        [Fact]
        public void Execute_WithALateBoundTarget_WritesTheValuesOnTheTarget()
        {
            // ToEntity shares the Target's attributes, so the values reach a late-bound Target as well.
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, this.notificationId);
            target[defraimp_ImporterNotification.Fields.defraimp_CommodityComplementsText] = DogComplements;
            target[defraimp_ImporterNotification.Fields.defraimp_IdentificationOfAnimalsText] = TwoDogIdentifiers;
            this.ForStep("Create", target);

            this.Execute();

            Assert.IsType<string>(target[defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText]);
            Assert.IsType<string>(target[defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText]);
            Assert.IsType<string>(target[defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes]);
            Assert.Equal(2, target[defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals]);
        }

        [Fact]
        public void Execute_OnCreate_IgnoresAPreImage()
        {
            var target = this.Notification();
            var before = target.Attributes.Keys.ToList();
            var image = this.Notification(DogComplements, TwoDogIdentifiers);
            this.ForStep("Create", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.Equal(before, target.Attributes.Keys.ToList());
        }

        [Fact]
        public void Execute_OnUpdateWithTheIdentificationOnly_UsesTheCommodityComplementsOfThePreImageForTheSpeciesName()
        {
            var target = this.Notification(identification: TwoDogIdentifiers);
            var image = this.Notification(DogComplements);
            this.ForStep("Update", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.StartsWith("SpeciesName: Canis familiaris; Microchip: jfsjhd28745837;", target.defraimp_CommodityIDTypes, StringComparison.Ordinal);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText));
        }

        [Fact]
        public void Execute_OnUpdateWithTheCommodityComplementsOnly_FormatsTheIdentificationOfThePreImage()
        {
            var target = this.Notification(commodityComplements: DogComplements);
            var image = this.Notification(identification: TwoDogIdentifiers);
            this.ForStep("Update", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.NotNull(target.defraimp_FormattedCommodityComplementsText);
            Assert.StartsWith("SpeciesName: Canis familiaris; Microchip: jfsjhd28745837;", target.defraimp_CommodityIDTypes, StringComparison.Ordinal);
            Assert.Equal(2, target.defraimp_commoditiesnumberofanimals);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_IdentificationOfAnimalsText));
        }

        [Fact]
        public void Execute_OnUpdateWithBothTexts_IgnoresThePreImage()
        {
            var target = this.Notification(
                "[{'commodityID':'NEW','complementID':1}]",
                "[{'complementID':1,'keyDataPair':[{'key':'quantity','data':'9'}]}]");
            var image = this.Notification(DogComplements, TwoDogIdentifiers);
            this.ForStep("Update", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.Equal(ComplementText("NEW", 1), target.defraimp_FormattedCommodityComplementsText);
            Assert.Equal(9, target.defraimp_commoditiesnumberofanimals);
            Assert.Equal(string.Empty, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_OnUpdateWhenTheTargetClearsAText_DoesNotFallBackToThePreImage()
        {
            var target = this.Notification(commodityComplements: null, identification: null);
            target.Attributes[defraimp_ImporterNotification.Fields.defraimp_CommodityComplementsText] = null;
            target.Attributes[defraimp_ImporterNotification.Fields.defraimp_IdentificationOfAnimalsText] = null;
            var image = this.Notification(DogComplements, TwoDogIdentifiers);
            this.ForStep("Update", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes));
        }

        [Fact]
        public void Execute_OnUpdateWhenNeitherTheTargetNorThePreImageHoldsAText_WritesNothing()
        {
            var target = this.Notification();
            var before = target.Attributes.Keys.ToList();
            var image = new defraimp_ImporterNotification { Id = this.notificationId };
            this.ForStep("Update", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.Equal(before, target.Attributes.Keys.ToList());
        }

        [Fact]
        public void Execute_OnUpdateWithTheMessageInAnotherCase_UsesThePreImage()
        {
            var target = this.Notification(identification: TwoDogIdentifiers);
            var image = this.Notification(DogComplements);
            this.ForStep("UPDATE", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.StartsWith("SpeciesName: Canis familiaris;", target.defraimp_CommodityIDTypes, StringComparison.Ordinal);
        }

        [Fact]
        public void Execute_WithInvalidIdentificationJson_WritesTheErrorTextAndTracesTheFailure()
        {
            var target = this.Notification(identification: "[{'complementID':");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText));
            Assert.Single(this.Runtime.Tracing.Messages, message => message.Contains("PopulateIdentificationFormatJson: Error: "));
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithInvalidCommodityComplementJson_WritesTheErrorTextOnly()
        {
            var target = this.Notification(commodityComplements: "not json", identification: TwoDogIdentifiers);
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals));
        }

        [Fact]
        public void Execute_WithInvalidJsonInThePreImage_WritesTheErrorText()
        {
            var target = this.Notification(identification: TwoDogIdentifiers);
            var image = this.Notification(commodityComplements: "not json");
            this.ForStep("Update", target).WithPreImage("PreImage", image);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WhenTheFormattingFails_OverwritesAnExistingIdentifierTypesValue()
        {
            var target = this.Notification(identification: "[{'complementID':");
            target.defraimp_CommodityIDTypes = "Existing";
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_WhenTheFormattingFails_TracesTheMessageAndStackOfTheFailure()
        {
            var target = this.Notification(identification: "[{'complementID':");
            this.ForStep("Create", target);

            this.Execute();

            var trace = Assert.Single(this.Runtime.Tracing.Messages);
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T.*: PopulateIdentificationFormatJson: Error: ", trace);
            Assert.Contains(" at ", trace);
        }

        // Suspected defect pinned by this test: a failure in the identification leaves the commodity complement text
        // that was already written, so the Target is partly formatted. Delete this test when the behaviour is decided.
        [Fact]
        public void Execute_WhenTheIdentificationFailsAfterTheCommodityComplementsWereFormatted_KeepsTheFormattedComplements()
        {
            var target = this.Notification(DogComplements, "[{'complementID':");
            this.ForStep("Create", target);

            this.Execute();

            Assert.NotNull(target.defraimp_FormattedCommodityComplementsText);
            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
        }

        // Suspected defect pinned by this test: a value that does not convert fails the whole formatting, after the
        // values read before it were already written. Delete this test when the behaviour is decided.
        [Fact]
        public void Execute_WithAQuantityThatIsNotANumber_KeepsTheWeightWrittenBeforeTheFailure()
        {
            var target = this.Notification(
                identification: "[{'complementID':1,'keyDataPair':[{'key':'imp_weight','data':'5'},{'key':'quantity','data':'many'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal("5", target.defraimp_Weight);
            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText));
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_commoditiesnumberofanimals));
        }

        // Suspected defect pinned by this test: an identifier with no data fails the whole formatting.
        [Fact]
        public void Execute_WithAnIdentifierThatHasNoData_WritesTheErrorText()
        {
            var target = this.Notification(identification: "[{'complementID':1,'identifiers':[{'speciesNumber':1}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedIdentificationofAnimalsText));
        }

        // Suspected defect pinned by this test: a key data pair with no data fails the whole formatting.
        [Fact]
        public void Execute_WithAKeyDataPairThatHasNoData_WritesTheErrorText()
        {
            var target = this.Notification(identification: "[{'complementID':1,'keyDataPair':[{'key':'quantity'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
        }

        // Suspected defect pinned by this test: a key data pair with no key fails the whole formatting.
        [Fact]
        public void Execute_WithAKeyDataPairThatHasNoKey_WritesTheErrorText()
        {
            var target = this.Notification(identification: "[{'complementID':1,'keyDataPair':[{'data':'1'}]}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
        }

        // Suspected defect pinned by this test: the single quotes of the JSON are replaced by double quotes before it is
        // read, so an apostrophe inside a value breaks it.
        [Fact]
        public void Execute_WithAnApostropheInAValue_WritesTheErrorText()
        {
            var target = this.Notification(commodityComplements: "[{'commodityID':'1','commodityDescription':'Children's animals','complementID':1}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_FormattedCommodityComplementsText));
        }

        // Suspected defect pinned by this test: a complement without a species identifier fails the formatting of an
        // identification that names a species.
        [Fact]
        public void Execute_WhenAComplementHasNoSpeciesIdAndTheIdentificationNamesOne_WritesTheErrorText()
        {
            var target = this.Notification(
                "[{'commodityID':'1','complementID':1}]",
                "[{'complementID':1,'speciesID':'9'}]");
            this.ForStep("Create", target);

            this.Execute();

            Assert.Equal(ErrorText, target.defraimp_CommodityIDTypes);
        }

        [Fact]
        public void Execute_OnUpdateWithoutThePreImage_Fails()
        {
            // The legacy plug-in failed with the dictionary's KeyNotFoundException, outside its catch. The migrated
            // plug-in fails with an InvalidPluginExecutionException, so this asserts on the failure only.
            var target = this.Notification(identification: TwoDogIdentifiers);
            this.Runtime
                .ForStep("Update", defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous)
                .WithTarget(target);

            Assert.ThrowsAny<Exception>(this.Execute);

            Assert.False(target.Contains(defraimp_ImporterNotification.Fields.defraimp_CommodityIDTypes));
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithoutATarget_Fails()
        {
            this.Runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous).WithoutTarget();

            Assert.ThrowsAny<Exception>(this.Execute);

            this.Runtime.Service.VerifyNoOtherCalls();
        }

        private static string ComplementText(string commodityId, int complementId)
        {
            return "CommodityID: " + commodityId + NewLine
                + "Commodity Description: " + NewLine
                + "Complement ID: " + complementId + NewLine
                + "Complement Name: " + NewLine
                + "SpeciesID: " + NewLine
                + "Species Name: " + NewLine
                + "Species Type: " + NewLine
                + "Species Class Name: " + NewLine
                + "Species Class: " + NewLine
                + "Species Nomination: " + NewLine
                + "Species Common Name: " + NewLine
                + NewLine + "-------------" + NewLine;
        }

        // An Update always has its PreImage, which holds neither text unless a test sets it.
        private PluginRuntime ForStep(string message, Entity target)
        {
            var runtime = this.Runtime
                .ForStep(message, defraimp_ImporterNotification.EntityLogicalName, PluginStages.PreOperation, PluginModes.Synchronous)
                .WithTarget(target);
            return string.Equals(message, "Update", StringComparison.OrdinalIgnoreCase)
                ? runtime.WithPreImage("PreImage", new defraimp_ImporterNotification { Id = this.notificationId })
                : runtime;
        }

        private defraimp_ImporterNotification Notification(string commodityComplements = null, string identification = null)
        {
            var notification = new defraimp_ImporterNotification { Id = this.notificationId, defraimp_Name = "Notification" };
            if (commodityComplements != null)
            {
                notification.defraimp_CommodityComplementsText = commodityComplements;
            }

            if (identification != null)
            {
                notification.defraimp_IdentificationOfAnimalsText = identification;
            }

            return notification;
        }
    }
}
