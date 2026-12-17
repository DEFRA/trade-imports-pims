type FormType = ReturnType<Xrm.Ui['getFormType']>;
const FORM_TYPE_CREATE = 1 as FormType;
const RELATED_IMPORTER_NOTIFICATION_ATTRIBUTE = 'defraimp_relatedimporternotification';
const RELATED_IMPORT_RECORD_ATTRIBUTE = 'defraimp_relatedimportapplication';

const IMPORT_RECORD_ENTITY = 'defraimp_importapplication';
const IMPORTER_NOTIFICATION_ENTITY = 'defraimp_importernotification';
const PRIMARY_IMPORTER_NOTIFICATION_ATTRIBUTE = 'defraimp_primaryimporternotificationid';
const PRIMARY_IMPORTER_NOTIFICATION_VALUE_FIELD = '_defraimp_primaryimporternotificationid_value';
const PRIMARY_IMPORTER_NOTIFICATION_NAME_ANNOTATION =
  '_defraimp_primaryimporternotificationid_value@OData.Community.Display.V1.FormattedValue';
const MISSING_RELATED_RECORD_NOTIFICATION_ID = 'missingRelatedRecordError';
const MISSING_RELATED_RECORD_MESSAGE =
  "Please complete either the 'Related Importer Notification' or 'Related Import Record' field";

let currentFormContext: Xrm.FormContext | undefined;
let autoPopulatedImporterNotificationId: string | undefined;

export function onLoad(executionContext: Xrm.Events.EventContext): void {
  currentFormContext = executionContext.getFormContext();
  lockPopulatedRelatedRecordFields(currentFormContext);
  showHideSampleTestsBasedOnSamplingRequired(currentFormContext);
  registerImportRecordFilter(currentFormContext);
}

// The Quick Create form does not carry the SamplesTestsRequired subgrid, so it gets its own
// handler rather than reusing onLoad.
export function onLoadQuickCreateForm(executionContext: Xrm.Events.EventContext): void {
  currentFormContext = executionContext.getFormContext();
  lockPopulatedRelatedRecordFields(currentFormContext);
  registerImportRecordFilter(currentFormContext);
  if (!hasLookupValue(currentFormContext, RELATED_IMPORTER_NOTIFICATION_ATTRIBUTE)) {
    void populateImporterNotificationFromImportRecord(currentFormContext);
  }
}

// Restricts the Related Import Record lookup's search results to Import Records whose Primary
// Importer Notification matches the currently selected Related Importer Notification.
function registerImportRecordFilter(formContext: Xrm.FormContext): void {
  requiredControl<Xrm.Controls.LookupControl>(formContext, RELATED_IMPORT_RECORD_ATTRIBUTE).addPreSearch(
    () => filterImportRecordsByNotification(formContext)
  );
}

function filterImportRecordsByNotification(formContext: Xrm.FormContext): void {
  const notification = requiredAttribute<Xrm.Attributes.LookupAttribute>(
    formContext,
    RELATED_IMPORTER_NOTIFICATION_ATTRIBUTE
  ).getValue();

  if (notification === null || notification.length === 0) {
    return;
  }

  const filter = `<filter type="and"><condition attribute="${PRIMARY_IMPORTER_NOTIFICATION_ATTRIBUTE}" operator="eq" value="${notification[0].id}" /></filter>`;

  requiredControl<Xrm.Controls.LookupControl>(formContext, RELATED_IMPORT_RECORD_ATTRIBUTE).addCustomFilter(
    filter
  );
}

// On create, a related record passed in by the calling context (e.g. a subgrid) is fixed.
function lockPopulatedRelatedRecordFields(formContext: Xrm.FormContext): void {
  if (formContext.ui.getFormType() !== FORM_TYPE_CREATE) {
    return;
  }

  for (const name of [RELATED_IMPORTER_NOTIFICATION_ATTRIBUTE, RELATED_IMPORT_RECORD_ATTRIBUTE]) {
    if (hasLookupValue(formContext, name)) {
      requiredAttribute<Xrm.Attributes.LookupAttribute>(formContext, name).controls.forEach(
        (control) => control.setDisabled(true)
      );
    }
  }
}

export function onSave(executionContext: Xrm.Events.SaveEventContext): void {
  validateRelatedRecord(executionContext);
}

function validateRelatedRecord(executionContext: Xrm.Events.SaveEventContext): void {
  const formContext = executionContext.getFormContext();
  const hasImporterNotification = hasLookupValue(formContext, RELATED_IMPORTER_NOTIFICATION_ATTRIBUTE);
  const hasImportRecord = hasLookupValue(formContext, RELATED_IMPORT_RECORD_ATTRIBUTE);

  if (hasImporterNotification || hasImportRecord) {
    formContext.ui.clearFormNotification(MISSING_RELATED_RECORD_NOTIFICATION_ID);
    return;
  }

  executionContext.getEventArgs().preventDefault();
  formContext.ui.setFormNotification(
    MISSING_RELATED_RECORD_MESSAGE,
    'ERROR',
    MISSING_RELATED_RECORD_NOTIFICATION_ID
  );
}

function hasLookupValue(formContext: Xrm.FormContext, name: string): boolean {
  const value = requiredAttribute<Xrm.Attributes.LookupAttribute>(formContext, name).getValue();
  return value !== null && value.length > 0;
}

// The solution registration intentionally does not pass execution context to this handler.
export function onChangeSamplingRequired(): void {
  if (!currentFormContext) {
    return;
  }

  showHideSampleTestsBasedOnSamplingRequired(currentFormContext);
}

// The solution registration intentionally does not pass execution context to this handler.
export function onChangeRelatedImportRecord(): void {
  if (!currentFormContext) {
    return;
  }

  void populateImporterNotificationFromImportRecord(currentFormContext);
}

async function populateImporterNotificationFromImportRecord(
  formContext: Xrm.FormContext
): Promise<void> {
  if (formContext.ui.getFormType() !== FORM_TYPE_CREATE) {
    return;
  }

  const importRecord = requiredAttribute<Xrm.Attributes.LookupAttribute>(
    formContext,
    RELATED_IMPORT_RECORD_ATTRIBUTE
  ).getValue();

  if (importRecord === null || importRecord.length === 0) {
    return;
  }

  try {
    const record: Record<string, string | undefined> = await Xrm.WebApi.retrieveRecord(
      IMPORT_RECORD_ENTITY,
      importRecord[0].id,
      `?$select=${PRIMARY_IMPORTER_NOTIFICATION_VALUE_FIELD}`
    );

    const currentImportRecord = requiredAttribute<Xrm.Attributes.LookupAttribute>(
      formContext,
      RELATED_IMPORT_RECORD_ATTRIBUTE
    ).getValue();
    if (currentImportRecord?.[0]?.id !== importRecord[0].id) {
      return;
    }

    const id = record[PRIMARY_IMPORTER_NOTIFICATION_VALUE_FIELD];

    const notificationAttribute = requiredAttribute<Xrm.Attributes.LookupAttribute>(
      formContext,
      RELATED_IMPORTER_NOTIFICATION_ATTRIBUTE
    );

    // No Importer Notification is associated with the Import Record: clear a previously
    // auto-populated value, but leave a manual selection untouched.
    if (!id) {
      const currentNotificationId = notificationAttribute.getValue()?.[0]?.id;
      if (
        autoPopulatedImporterNotificationId !== undefined &&
        currentNotificationId !== undefined &&
        normaliseId(currentNotificationId) === autoPopulatedImporterNotificationId
      ) {
        notificationAttribute.setValue(null);
      }
      autoPopulatedImporterNotificationId = undefined;
      return;
    }

    autoPopulatedImporterNotificationId = normaliseId(id);
    notificationAttribute.setValue([
      {
        id,
        name: record[PRIMARY_IMPORTER_NOTIFICATION_NAME_ANNOTATION] ?? '',
        entityType: IMPORTER_NOTIFICATION_ENTITY,
      },
    ]);
  } catch {
    // Best-effort enrichment: a failed lookup leaves the field as the user left it.
  }
}

function normaliseId(id: string): string {
  return id.replace(/[{}]/g, '').toLowerCase();
}

function showHideSampleTestsBasedOnSamplingRequired(context: Xrm.FormContext): void {
  const isSamplingRequired = requiredAttribute<Xrm.Attributes.BooleanAttribute>(
    context,
    'defraimp_samplingrequired'
  ).getValue();
  requiredGridControl(context, 'SamplesTestsRequired').setVisible(isSamplingRequired === true);
}

function requiredAttribute<T extends Xrm.Attributes.Attribute>(
  formContext: Xrm.FormContext,
  name: string
): T {
  const attribute = formContext.getAttribute<T>(name);
  if (!attribute) {
    throw new Error(`Required attribute '${name}' was not found.`);
  }

  return attribute;
}

function requiredGridControl(formContext: Xrm.FormContext, name: string): Xrm.Controls.GridControl {
  const control = formContext.getControl<Xrm.Controls.GridControl>(name);
  if (!control) {
    throw new Error(`Required grid control '${name}' was not found.`);
  }

  return control;
}

function requiredControl<T extends Xrm.Controls.StandardControl>(
  formContext: Xrm.FormContext,
  name: string
): T {
  const control = formContext.getControl<T>(name);
  if (!control) {
    throw new Error(`Required control '${name}' was not found.`);
  }

  return control;
}
