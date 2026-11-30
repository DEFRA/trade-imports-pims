@issue:US-049
Feature: View an Import Record

# Known product behavior gap in CIT: Contacted Due to Non-Compliance and Non-Compliance Status are editable on the Import Record form.
@acceptance-criteria:us-049-2 @ignore @defect
Scenario: A caseworker views an Import Record's non-compliance details
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Import Record linked to a non-compliant Importer Notification of type 'No Health Certificate'
	When I select the 'Non-Compliance' tab
	Then I see the following fields
		| Field                           | Editable |
		| Contacted Due to Non-Compliance | false    |
		| Date Email Sent                 |          |
		| Date Telephone Call Made        |          |
		| Type of Non-Compliance          |          |
		| IRMS Person Responsible         |          |
		| Non-Compliance Status           | false    |
		| PIMS Status                     |          |
		| Date Completed                  |          |
	And I do not see the following fields
		| Field            |
		| Non-Compliance Other Comments |

# Known product behavior gap in CIT: Importer Notification non-compliance fields are shown in a read-only quick view on the Import Record form.
@acceptance-criteria:us-049-3 @ignore @defect
Scenario: A caseworker views an Importer Notification's non-compliance details on an Import Record
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Import Record linked to a non-compliant Importer Notification of type 'No Health Certificate'
	When I select the 'Non-Compliance' tab
	Then I see the following fields
		| Field                                                                                       | Editable |
		| Contacted Due to Non-Compliance <ImportNotificationNonCompliance.defraimp_contactedduetononcompliance> | true     |
		| Non-Compliance Status <ImportNotificationNonCompliance.defraimp_noncompliancestatus>       | true     |
