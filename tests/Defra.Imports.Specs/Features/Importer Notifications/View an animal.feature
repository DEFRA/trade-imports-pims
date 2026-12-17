@issue:60633
Feature: View an animal

@acceptance-criteria:60633-2
Scenario: A caseworker views an animal's fields
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an animal of an Importer Notification
	Then I see the following fields
		| Field                  |
		| Name                   |
		| Species                |
		| Importer Notification  |
		| Address Line 1         |
		| Address Line 2         |
		| City                   |
		| County                 |
		| Post Code              |
		| Country                |
		| Telephone              |
		| Email                  |

@issue:63979 @acceptance-criteria:63979-1 @acceptance-criteria:63979-3
Scenario: A caseworker views the Identifier subgrid on an animal
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an animal of an Importer Notification
	Then I see a 'Related Identifiers' subgrid with the following columns
		| Name | Value |
