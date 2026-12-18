@issue:63979
Feature: View an identifier

@acceptance-criteria:63979-2
Scenario: A caseworker views an identifier's fields
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an identifier of an Animal
	Then I see the following fields
		| Field  |
		| Animal |
		| Name   |
		| Value  |
