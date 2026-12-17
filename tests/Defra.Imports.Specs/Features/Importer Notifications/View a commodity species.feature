@issue:US-044
Feature: View a commodity species

@acceptance-criteria:us-044-1
Scenario: A caseworker views a commodity species
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened a commodity species of an Importer Notification
	Then I see the following fields
		| Field                 |
		| Complement Id         |
		| Complement Name       |
		| Commodity Id          |
		| Commodity Description |
		| Importer Notification |
		| Number of Animals     |
		| Number of Packages    |
		| Species Id            |
		| Species Name          |
		| Species Nomination    |
		| Species Type Name     |
		| Species Type          |
		| Species Class Name    |
		| Species Class         |
		| Species Family Name   |
		| Species Family        |
		| Species Common Name   |

@issue:60633 @acceptance-criteria:60633-1 @acceptance-criteria:60633-3
Scenario: A caseworker views the Animal Details subgrid on a commodity species of a GBN-AG Importer Notification
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened a commodity species of an Importer Notification of type 'GBNAG'
	When I select the 'Animal' tab
	Then I see an 'Animal Details' subgrid with the following columns
		| Name | Importer Notification | Address Line 1 | Address Line 2 | City | Post Code | Country | Telephone | Email |
