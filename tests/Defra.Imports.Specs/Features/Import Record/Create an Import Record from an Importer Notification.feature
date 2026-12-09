@issue:US-001
Feature: Create an Import Record from an Importer Notification

# The deployed Import Record Type label is 'Import Notification'; AC-7, AC-9 and AC-17 call it 'Importer Notification'.
# Labels as they appear on the form, which differ from AC-17: 'Point of Entry' (Port of Entry), 'Purpose of Movement' (Purpose), 'IPAFFS Species ID' (Species ID).
# Commodity Type is set from the copied Commodity Code. Commodity ID Types and Commodity Identifiers show the Importer Notification's own values through the Primary Importer Notification. IV65 Sent and Warble Fly are set by the caseworker, not copied (IMTA-8219).
Background:
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Importer Notification with a Watch Flag and Countries of Transit
	When I click the 'Create Import Record From Notification' command
	And I open the Import Record created from the Importer Notification

@acceptance-criteria:us-001-7 @acceptance-criteria:us-001-9 @acceptance-criteria:us-001-13 @acceptance-criteria:us-001-14 @acceptance-criteria:us-001-17
Scenario: A caseworker creates an Import Record
	Then the Primary Importer Notification is the Importer Notification
	And I see a value of 'Import Notification' in the 'Import Record Type' field
	And the following fields are the same as the Importer Notification
		| Field                |
		| Devolved Office      |
		| Commodity Code       |
		| Purpose of Movement  |
		| Country of Origin    |
		| Point of Entry       |
		| Imp Type             |
		| Quantity             |
		| IPAFFS Species ID    |
		| Transporter Type     |
	And the Date Importer Notification Received is the Importer Notification's Submission Date
	And the following related records are the same as the Importer Notification
		| Grid                |
		| Watch Flags         |
		| Countries of Transit |
