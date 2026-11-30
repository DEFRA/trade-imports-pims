@issue:US-049
Feature: View an Import Record

# Known product defect in CIT: Other Comments in the Importer Notification quick view is visible when the type of non-compliance is not 'Other'.
@acceptance-criteria:us-049-2 @acceptance-criteria:us-049-3 @ignore @defect
Scenario: A caseworker views an Import Record's non-compliance details
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened an Import Record linked to a non-compliant Importer Notification of type 'No Health Certificate'
	When I select the 'Non-Compliance' tab
	Then I see the following fields
		| Field                                                                                                  | Editable |
		| Contacted Due to Non-Compliance <ImportNotificationNonCompliance.defraimp_contactedduetononcompliance> | false    |
		| Date Email Sent <ImportNotificationNonCompliance.defraimp_dateemailsent>                               | false    |
		| Date Telephone Call Made <ImportNotificationNonCompliance.defraimp_datetelephonecallmade>              | false    |
		| Type of Non-Compliance <ImportNotificationNonCompliance.defraimp_typeofnoncompliance>                  | false    |
		| IRMS Person Responsible <ImportNotificationNonCompliance.defraimp_irmspersonresponsible>               | false    |
		| Non-Compliance Status <ImportNotificationNonCompliance.defraimp_noncompliancestatus>                   | false    |
		| PIMS Status <ImportNotificationNonCompliance.defraimp_pimsstatus>                                      | false    |
		| Date Completed <ImportNotificationNonCompliance.defraimp_datecompleted>                                | false    |
	And I do not see the following fields
		| Field                                                                                |
		| Other Comments <ImportNotificationNonCompliance.defraimp_noncomplianceothercomments> |
