import {
  flushPromises,
  makeAttr,
  makeControl,
  makeFormContext,
  makeExecutionContext,
  setupXrm,
} from './xrm-mock.helper';

let xrm: ReturnType<typeof setupXrm>;

// postimportcheck.form.ts stores formContext at module level, so reset modules
// between tests to avoid state bleed-through.
let subject: typeof import('../src/postimportcheck.form');

beforeEach(() => {
  jest.resetModules();
  xrm = setupXrm();
  // eslint-disable-next-line @typescript-eslint/no-require-imports, @typescript-eslint/no-unsafe-assignment
  subject = require('../src/postimportcheck.form');
});

function getPreventDefaultMock(
  executionContext: ReturnType<typeof makeExecutionContext>
): jest.Mock {
  return (
    executionContext.getEventArgs() as {
      preventDefault: jest.Mock;
    }
  ).preventDefault;
}

function buildCtx(samplingRequired: boolean | null) {
  const gridControl = makeControl();
  const attrs = {
    defraimp_samplingrequired: makeAttr(samplingRequired),
  };
  const fc = makeFormContext(attrs, { SamplesTestsRequired: gridControl });
  return { fc, gridControl };
}

// ---------------------------------------------------------------------------
// onLoad
// ---------------------------------------------------------------------------

describe('onLoad', () => {
  test('shows SamplesTestsRequired grid when defraimp_samplingrequired is true', () => {
    const gridControl = makeControl();
    const attrs = {
      defraimp_samplingrequired: makeAttr(true),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: gridControl });
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(gridControl.setVisible).toHaveBeenCalledWith(true);
  });

  test('hides SamplesTestsRequired grid when defraimp_samplingrequired is false', () => {
    const gridControl = makeControl();
    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: gridControl });
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(gridControl.setVisible).toHaveBeenCalledWith(false);
  });

  test('hides SamplesTestsRequired grid when defraimp_samplingrequired is null', () => {
    const gridControl = makeControl();
    const attrs = {
      defraimp_samplingrequired: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: gridControl });
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(gridControl.setVisible).toHaveBeenCalledWith(false);
  });

  test('does not populate the importer notification, even when the import record is set on a create form', async () => {
    const importRecordId = 'import-123';
    xrm.WebApi.retrieveRecord = jest.fn();

    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr([
        { id: importRecordId, name: 'Import Record', entityType: 'defraimp_importapplication' },
      ]),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: makeControl() }, {}, { formType: 1 });

    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);

    await flushPromises();

    expect(xrm.WebApi.retrieveRecord).not.toHaveBeenCalled();
  });
});

// ---------------------------------------------------------------------------
// Related Import Record lookup filter (registered by both load handlers)
// ---------------------------------------------------------------------------

describe('Related Import Record filter', () => {
  const loaders: Array<[string, (ctx: Xrm.Events.EventContext) => void]> = [
    ['onLoad', (ctx) => subject.onLoad(ctx)],
    ['onLoadQuickCreateForm', (ctx) => subject.onLoadQuickCreateForm(ctx)],
  ];

  function buildFilterCtx(notification: unknown) {
    const importRecordControl = makeControl();
    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimporternotification: makeAttr(notification),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(
      attrs,
      {
        SamplesTestsRequired: makeControl(),
        defraimp_relatedimportapplication: importRecordControl,
      },
      {},
      { formType: 1 }
    );
    return { fc, importRecordControl };
  }

  test.each(loaders)(
    'registers a pre-search handler on the Related Import Record lookup (%s)',
    (_name, load) => {
      const { fc, importRecordControl } = buildFilterCtx(null);

      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);

      expect(importRecordControl.addPreSearch).toHaveBeenCalledWith(expect.any(Function));
    }
  );

  test.each(loaders)(
    'filters Import Records by the selected Related Importer Notification (%s)',
    (_name, load) => {
      const notificationId = 'notification-456';
      const { fc, importRecordControl } = buildFilterCtx([
        { id: notificationId, name: 'Notification', entityType: 'defraimp_importernotification' },
      ]);

      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
      const preSearchHandler = importRecordControl.addPreSearch.mock.calls[0][0];
      preSearchHandler();

      expect(importRecordControl.addCustomFilter).toHaveBeenCalledWith(
        `<filter type="and"><condition attribute="defraimp_primaryimporternotificationid" operator="eq" value="${notificationId}" /></filter>`
      );
    }
  );

  test.each(loaders)(
    'does not filter when no Related Importer Notification is selected (%s)',
    (_name, load) => {
      const { fc, importRecordControl } = buildFilterCtx(null);

      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
      const preSearchHandler = importRecordControl.addPreSearch.mock.calls[0][0];
      preSearchHandler();

      expect(importRecordControl.addCustomFilter).not.toHaveBeenCalled();
    }
  );
});
// ---------------------------------------------------------------------------

describe('onLoadQuickCreateForm', () => {
  test('populates importer notification without requiring the SamplesTestsRequired control', async () => {
    const importRecordId = 'import-123';
    const importerNotificationId = 'notification-456';
    const importerNotificationName = 'Test Notification';

    xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({
      _defraimp_primaryimporternotificationid_value: importerNotificationId,
      '_defraimp_primaryimporternotificationid_value@OData.Community.Display.V1.FormattedValue':
        importerNotificationName,
    });

    const attrs = {
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr([
        { id: importRecordId, name: 'Import Record', entityType: 'defraimp_importapplication' },
      ]),
    };
    // No SamplesTestsRequired control, unlike the main form: the Quick Create form does not carry it.
    const fc = makeFormContext(attrs, {}, {}, { formType: 1 });

    expect(() =>
      subject.onLoadQuickCreateForm(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext)
    ).not.toThrow();

    await flushPromises();

    expect(xrm.WebApi.retrieveRecord).toHaveBeenCalledWith(
      'defraimp_importapplication',
      importRecordId,
      '?$select=_defraimp_primaryimporternotificationid_value'
    );
    expect(attrs.defraimp_relatedimporternotification.setValue).toHaveBeenCalledWith([
      {
        id: importerNotificationId,
        name: importerNotificationName,
        entityType: 'defraimp_importernotification',
      },
    ]);
  });

  test('does not overwrite a notification already populated at load', async () => {
    xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({
      _defraimp_primaryimporternotificationid_value: 'other-notification',
    });

    const attrs = {
      defraimp_relatedimporternotification: makeAttr([
        { id: 'n-1', name: 'Existing', entityType: 'defraimp_importernotification' },
      ]),
      defraimp_relatedimportapplication: makeAttr([
        { id: 'import-123', name: 'Import Record', entityType: 'defraimp_importapplication' },
      ]),
    };
    const fc = makeFormContext(attrs, {}, {}, { formType: 1 });

    subject.onLoadQuickCreateForm(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    await flushPromises();

    expect(xrm.WebApi.retrieveRecord).not.toHaveBeenCalled();
    expect(attrs.defraimp_relatedimporternotification.setValue).not.toHaveBeenCalled();
  });

  test('does not populate importer notification when import record is not selected', async () => {
    xrm.WebApi.retrieveRecord = jest.fn();

    const attrs = {
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, {}, {}, { formType: 1 });

    subject.onLoadQuickCreateForm(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);

    await flushPromises();

    expect(xrm.WebApi.retrieveRecord).not.toHaveBeenCalled();
  });

  test('leaves importer notification blank when the import record has none associated', async () => {
    const importRecordId = 'import-123';
    xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({});

    const attrs = {
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr([
        { id: importRecordId, name: 'Import Record', entityType: 'defraimp_importapplication' },
      ]),
    };
    const fc = makeFormContext(attrs, {}, {}, { formType: 1 });

    subject.onLoadQuickCreateForm(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);

    await flushPromises();

    expect(attrs.defraimp_relatedimporternotification.setValue).not.toHaveBeenCalled();
  });

  test('leaves importer notification unchanged when the lookup call is rejected', async () => {
    const importRecordId = 'import-123';
    xrm.WebApi.retrieveRecord = jest.fn().mockRejectedValue(new Error('offline'));

    const attrs = {
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr([
        { id: importRecordId, name: 'Import Record', entityType: 'defraimp_importapplication' },
      ]),
    };
    const fc = makeFormContext(attrs, {}, {}, { formType: 1 });

    expect(() =>
      subject.onLoadQuickCreateForm(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext)
    ).not.toThrow();

    await flushPromises();

    expect(attrs.defraimp_relatedimporternotification.setValue).not.toHaveBeenCalled();
  });

  test('stores the form context so onChangeRelatedImportRecord can use it afterwards', async () => {
    const importRecordId = 'import-999';
    xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({});

    const attrs = {
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, {}, {}, { formType: 1 });
    subject.onLoadQuickCreateForm(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    await flushPromises();

    attrs.defraimp_relatedimportapplication.getValue.mockReturnValue([
      { id: importRecordId, name: 'Import Record', entityType: 'defraimp_importapplication' },
    ]);

    subject.onChangeRelatedImportRecord();
    await flushPromises();

    expect(xrm.WebApi.retrieveRecord).toHaveBeenCalledWith(
      'defraimp_importapplication',
      importRecordId,
      '?$select=_defraimp_primaryimporternotificationid_value'
    );
  });
});

// ---------------------------------------------------------------------------
// Locking populated related record fields on create
// ---------------------------------------------------------------------------

describe('locking populated related record fields', () => {
  const lookup = [{ id: '1', name: 'x', entityType: 'e' }];

  function buildLockCtx(notification: unknown, importRecord: unknown, formType: number) {
    const notificationControl = makeControl();
    const importRecordControl = makeControl();
    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimporternotification: {
        ...makeAttr(notification),
        controls: [notificationControl],
      },
      defraimp_relatedimportapplication: {
        ...makeAttr(importRecord),
        controls: [importRecordControl],
      },
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: makeControl() }, {}, { formType });
    return { fc, notificationControl, importRecordControl };
  }

  const loaders: Array<[string, (ctx: Xrm.Events.EventContext) => void]> = [
    ['onLoad', (ctx) => subject.onLoad(ctx)],
    ['onLoadQuickCreateForm', (ctx) => subject.onLoadQuickCreateForm(ctx)],
  ];

  describe.each(loaders)('%s', (_name, load) => {
    test('disables only the populated field on a create form', () => {
      xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({});
      const { fc, notificationControl, importRecordControl } = buildLockCtx(lookup, null, 1);
      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
      expect(notificationControl.setDisabled).toHaveBeenCalledWith(true);
      expect(importRecordControl.setDisabled).not.toHaveBeenCalled();
    });

    test('disables both fields when both are populated on a create form', () => {
      xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({});
      const { fc, notificationControl, importRecordControl } = buildLockCtx(lookup, lookup, 1);
      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
      expect(notificationControl.setDisabled).toHaveBeenCalledWith(true);
      expect(importRecordControl.setDisabled).toHaveBeenCalledWith(true);
    });

    test('disables neither field when both are empty on a create form', () => {
      const { fc, notificationControl, importRecordControl } = buildLockCtx(null, [], 1);
      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
      expect(notificationControl.setDisabled).not.toHaveBeenCalled();
      expect(importRecordControl.setDisabled).not.toHaveBeenCalled();
    });

    test('does not disable populated fields on an update form', () => {
      xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({});
      const { fc, notificationControl, importRecordControl } = buildLockCtx(lookup, lookup, 2);
      load(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
      expect(notificationControl.setDisabled).not.toHaveBeenCalled();
      expect(importRecordControl.setDisabled).not.toHaveBeenCalled();
    });
  });
});

// ---------------------------------------------------------------------------
// onChangeRelatedImportRecord (uses module-level formContext stored by onLoad)
// ---------------------------------------------------------------------------

describe('onChangeRelatedImportRecord', () => {
  test('does nothing when called before onLoad stores a form context', () => {
    expect(() => subject.onChangeRelatedImportRecord()).not.toThrow();
    expect(xrm.WebApi.retrieveRecord).not.toHaveBeenCalled();
  });

  test('populates importer notification when the related import record is changed on a create form', async () => {
    const importRecordId = 'import-789';
    const importerNotificationId = 'notification-321';
    const importerNotificationName = 'Changed Notification';

    xrm.WebApi.retrieveRecord = jest.fn().mockResolvedValue({
      _defraimp_primaryimporternotificationid_value: importerNotificationId,
      '_defraimp_primaryimporternotificationid_value@OData.Community.Display.V1.FormattedValue':
        importerNotificationName,
    });

    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: makeControl() }, {}, { formType: 1 });
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    await flushPromises();

    // The user selects a Related Import Record after the create form has loaded.
    attrs.defraimp_relatedimportapplication.getValue.mockReturnValue([
      { id: importRecordId, name: 'Import Record', entityType: 'defraimp_importapplication' },
    ]);

    subject.onChangeRelatedImportRecord();
    await flushPromises();

    expect(xrm.WebApi.retrieveRecord).toHaveBeenCalledWith(
      'defraimp_importapplication',
      importRecordId,
      '?$select=_defraimp_primaryimporternotificationid_value'
    );
    expect(attrs.defraimp_relatedimporternotification.setValue).toHaveBeenCalledWith([
      {
        id: importerNotificationId,
        name: importerNotificationName,
        entityType: 'defraimp_importernotification',
      },
    ]);
  });

  test('clears an auto-populated notification when the new import record has no notification', async () => {
    xrm.WebApi.retrieveRecord = jest
      .fn()
      .mockResolvedValueOnce({
        _defraimp_primaryimporternotificationid_value: 'notification-A',
        '_defraimp_primaryimporternotificationid_value@OData.Community.Display.V1.FormattedValue':
          'Notification A',
      })
      .mockResolvedValueOnce({ _defraimp_primaryimporternotificationid_value: null });

    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimporternotification: makeAttr(null),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: makeControl() }, {}, { formType: 1 });
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    await flushPromises();

    attrs.defraimp_relatedimportapplication.getValue.mockReturnValue([
      { id: 'import-A', name: 'A', entityType: 'defraimp_importapplication' },
    ]);
    subject.onChangeRelatedImportRecord();
    await flushPromises();

    attrs.defraimp_relatedimporternotification.getValue.mockReturnValue([
      { id: 'notification-A', name: 'Notification A', entityType: 'defraimp_importernotification' },
    ]);
    attrs.defraimp_relatedimportapplication.getValue.mockReturnValue([
      { id: 'import-B', name: 'B', entityType: 'defraimp_importapplication' },
    ]);
    subject.onChangeRelatedImportRecord();
    await flushPromises();

    expect(attrs.defraimp_relatedimporternotification.setValue).toHaveBeenLastCalledWith(null);
  });

  test('does not clear a manually selected notification when the new import record has no notification', async () => {
    xrm.WebApi.retrieveRecord = jest
      .fn()
      .mockResolvedValue({ _defraimp_primaryimporternotificationid_value: null });

    const attrs = {
      defraimp_samplingrequired: makeAttr(false),
      defraimp_relatedimporternotification: makeAttr([
        { id: 'manual-1', name: 'Manual', entityType: 'defraimp_importernotification' },
      ]),
      defraimp_relatedimportapplication: makeAttr(null),
    };
    const fc = makeFormContext(attrs, { SamplesTestsRequired: makeControl() }, {}, { formType: 1 });
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    await flushPromises();

    attrs.defraimp_relatedimportapplication.getValue.mockReturnValue([
      { id: 'import-B', name: 'B', entityType: 'defraimp_importapplication' },
    ]);
    subject.onChangeRelatedImportRecord();
    await flushPromises();

    expect(attrs.defraimp_relatedimporternotification.setValue).not.toHaveBeenCalled();
  });
});

// ---------------------------------------------------------------------------
// onSave - Save validation (related importer notification / related import record)
// ---------------------------------------------------------------------------

describe('onSave - related record validation', () => {
  const MESSAGE =
    "Please complete either the 'Related Importer Notification' or 'Related Import Record' field";
  const lookup = [{ id: '1', name: 'x', entityType: 'e' }];

  function buildSaveCtx(notification: unknown, importRecord: unknown) {
    const fc = makeFormContext(
      {
        defraimp_samplingrequired: makeAttr(false),
        defraimp_relatedimporternotification: makeAttr(notification),
        defraimp_relatedimportapplication: makeAttr(importRecord),
      },
      { SamplesTestsRequired: makeControl() }
    );
    return { fc };
  }

  test('prevents save and shows error when both lookups are blank', () => {
    const { fc } = buildSaveCtx(null, null);
    const saveCtx = makeExecutionContext(fc);
    subject.onSave(saveCtx as unknown as Xrm.Events.SaveEventContext);
    expect(getPreventDefaultMock(saveCtx)).toHaveBeenCalled();
    expect(fc.ui.setFormNotification).toHaveBeenCalledWith(
      MESSAGE,
      'ERROR',
      'missingRelatedRecordError'
    );
  });

  test('prevents save when lookups are empty arrays', () => {
    const { fc } = buildSaveCtx([], []);
    const saveCtx = makeExecutionContext(fc);
    subject.onSave(saveCtx as unknown as Xrm.Events.SaveEventContext);
    expect(getPreventDefaultMock(saveCtx)).toHaveBeenCalled();
  });

  test.each([
    ['notification only', lookup, null],
    ['import record only', null, lookup],
    ['both', lookup, lookup],
  ])('allows save when %s is populated', (_name, notification, importRecord) => {
    const { fc } = buildSaveCtx(notification, importRecord);
    const saveCtx = makeExecutionContext(fc);
    subject.onSave(saveCtx as unknown as Xrm.Events.SaveEventContext);
    expect(getPreventDefaultMock(saveCtx)).not.toHaveBeenCalled();
    expect(fc.ui.setFormNotification).not.toHaveBeenCalled();
    expect(fc.ui.clearFormNotification).toHaveBeenCalledWith('missingRelatedRecordError');
  });
});

// ---------------------------------------------------------------------------
// onChangeSamplingRequired (uses module-level formContext stored by onLoad)
// ---------------------------------------------------------------------------

describe('onChangeSamplingRequired', () => {
  test('does nothing when called before onLoad stores a form context', () => {
    expect(() => subject.onChangeSamplingRequired()).not.toThrow();
  });

  test('shows grid when sampling required attribute was true at load time', () => {
    const { fc, gridControl } = buildCtx(true);
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    gridControl.setVisible.mockClear();

    subject.onChangeSamplingRequired();
    expect(gridControl.setVisible).toHaveBeenCalledWith(true);
  });

  test('hides grid when sampling required attribute was false at load time', () => {
    const { fc, gridControl } = buildCtx(false);
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    gridControl.setVisible.mockClear();

    subject.onChangeSamplingRequired();
    expect(gridControl.setVisible).toHaveBeenCalledWith(false);
  });

  test('reflects latest attribute value not the value at load time', () => {
    const samplingAttr = makeAttr<boolean | null>(false);
    const gridControl = makeControl();
    const fc = makeFormContext(
      { defraimp_samplingrequired: samplingAttr },
      { SamplesTestsRequired: gridControl }
    );
    subject.onLoad(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);

    // Simulate attribute change after onLoad
    samplingAttr.getValue.mockReturnValue(true);
    gridControl.setVisible.mockClear();

    subject.onChangeSamplingRequired();
    expect(gridControl.setVisible).toHaveBeenCalledWith(true);
  });

  test('uses the formContext stored by the most recent onLoad call', () => {
    // First load with false
    const { fc: fc1, gridControl: grid1 } = buildCtx(false);
    subject.onLoad(makeExecutionContext(fc1) as unknown as Xrm.Events.EventContext);

    // Second load with a different context
    const { fc: fc2, gridControl: grid2 } = buildCtx(true);
    subject.onLoad(makeExecutionContext(fc2) as unknown as Xrm.Events.EventContext);

    grid1.setVisible.mockClear();
    grid2.setVisible.mockClear();

    subject.onChangeSamplingRequired();
    expect(grid2.setVisible).toHaveBeenCalledWith(true);
    expect(grid1.setVisible).not.toHaveBeenCalled();
  });
});
