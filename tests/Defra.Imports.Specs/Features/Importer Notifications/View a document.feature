@issue:63863
Feature: View a document

@acceptance-criteria:63863-2
Scenario: A caseworker views the available options for a document's Document Type
	Given I am logged in to the 'EU Imports' app as 'a caseworker'
	And I have opened a document of an Importer Notification
	# The caseworker has read-only access to documents, so the options are checked against the column metadata.
	Then the 'defraimp_documenttype' column of the 'defraimp_ipaffsdocument' table is configured with the following options
		| Option                                                     |
		| ITAHC                                                      |
		| DOCOM                                                      |
		| Commercial Invoice                                         |
		| Other                                                      |
		| Catch Certificate (Fish)                                   |
		| Commercial document                                        |
		| Latest Health Certificate                                  |
		| Health certificate                                         |
		| Licence/authorisation                                      |
		| Mycotoxin certification                                    |
		| Journey Log                                                |
		| Air waybill                                                |
		| Import permit                                              |
		| Letter of authority (Directive 2008/61/EC)                 |
		| Sea waybill                                                |
		| Rail waybill                                               |
		| Customs declaration                                        |
		| Bill of lading                                             |
		| Laboratory Sampling results for Aflatoxin (Reg 2019/1793)  |
		| Other veterinary certificate / veterinary declaration      |
		| Self-declaration                                           |
		| CITES permit/certificate                                   |
		| Packing list / species list                                |
