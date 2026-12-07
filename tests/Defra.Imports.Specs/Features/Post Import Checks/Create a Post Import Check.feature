@issue:62439
Feature: Create a Post Import Check

@issue:62439 @acceptance-criteria:62439-3 @acceptance-criteria:62439-4
Scenario: A caseworker creates a Post Import Check from an Importer Notification
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Importer Notification
	And I have selected the 'Post Import Checks' tab
	When I click to create a new record on the 'Post Import Checks' subgrid
	Then the 'Related Importer Notification' field is populated

@issue:62439 @acceptance-criteria:62439-6
Scenario: Caseworker cannot create Post Import Check without related record
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I am creating a new 'Post Import Check' record
	When I save the record
	Then I see an error notification on the form stating 'Please complete either the 'Related Importer Notification' or 'Related Import Record' field'

@issue:62472 @acceptance-criteria:62472-1
Scenario: A caseworker creates a Post Import Check from an Import Record
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Import Record
	And I have selected the 'Post Import Checks' tab
	When I click to create a new record on the 'Post Import Checks' subgrid
	Then the 'Related Importer Notification' field is populated

@issue:62472 @acceptance-criteria:62472-2
Scenario: A caseworker creates a Post Import Check with a Related Import Record
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I am creating a new 'Post Import Check' record
	When I select a Related Import Record
	Then the 'Related Importer Notification' field is populated
