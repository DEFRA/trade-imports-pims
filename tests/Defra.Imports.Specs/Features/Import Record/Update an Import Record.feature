@issue:US-001
Feature: Update an Import Record

# AC-11 (a note keeps its original creator after reassignment) is not automated yet: it needs a step that assigns a record to a different user and a step that reads the creator of a note. Agree the approach with the maintainer.

# AC-18 calls the fields Phone and Email; on the form they are Importer Telephone and Importer Email, which may be the renamed fields. Confirm with the Product Analyst.
# IMTA-5869 makes the importer email and telephone optional, so they are not asserted as mandatory.
Background:
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Import Record

@acceptance-criteria:us-001-18
Scenario: A caseworker updates an Import Record's importer contact details
	When I select the 'Importer' tab
	And I enter the following details
		| Field              | Value                  |
		| Importer Telephone | 07123456789            |
		| Importer Email     | caseworker@test.gov.uk |
	And I save the record
	Then the record is saved successfully
	# Defect: AC-18 also requires an optional CPH field, but there is no CPH field on the form.
	# And the 'CPH' field is optional

@acceptance-criteria:us-001-18
Scenario: A caseworker updates an Import Record's transporter address
	When I select the 'Transporter' tab
	And I enter the following details
		| Field    | Value         |
		| Line 1   | 1 Test Street |
		| Line 2   | Test Area     |
		| Line 3   | Test District |
		| City     | London        |
		| Postcode | SW1A 1AA      |
	And I save the record
	Then the record is saved successfully

@acceptance-criteria:us-001-1
Scenario: A caseworker updates an Import Record's IV65 details
	When I select the 'Summary' tab
	And I enter the following details
		| Field      | Value |
		| IV65 Sent? | true  |
	And I save the record
	Then the record is saved successfully
	And I see the following fields
		| Field                  |
		| IV65 Sent Date         |
		| IV65 Response Due Date |

@acceptance-criteria:us-001-1
Scenario: A caseworker updates an Import Record's Warble Fly treatment declaration
	When I select the 'Summary' tab
	And I enter the following details
		| Field                                     | Value |
		| Warble Fly Treatment Declaration Required | true  |
	And I save the record
	Then the record is saved successfully
	And I see the following fields
		| Field                                          |
		| Warble Fly Treatment Declaration Received Date |
