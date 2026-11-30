@issue:US-001
Feature: Create an Import Record

# The deployed labels are 'Import Notification' and 'CHED-A'; AC-7 says 'Importer Notification' and 'CHEDA'.
Background:
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have navigated to 'Case Management' -> 'Case Management' -> 'Import Records'
	When I click to create a new record from the view

@acceptance-criteria:us-001-1
Scenario: A caseworker creates an Import Record
	When I enter the following details
		| Field              | Value               |
		| Import Record Type | Import Notification |
		| Devolved Office    | IRMS - CIT          |
	And I save the record
	Then the record is saved successfully

# AC-12 lists only ITAHC, CHEDA and CHEDP, which contradicts AC-7. AC-7 is asserted. Whether DOCOM should be removed is to be investigated in IMTA-7778.
@acceptance-criteria:us-001-7
Scenario: A caseworker views the Import Record Types when creating an Import Record
	Then I can see the following options in the 'Import Record Type' field
		| Option                |
		| Import Notification   |
		| Health Certificate    |
		| ITAHC - Landbridge    |
		| CHED-A                |
		| CHEDP                 |
		| DOCOM                 |
		| ITAHC                 |
	And the following fields are empty
		| Field              |
		| Import Record Type |
