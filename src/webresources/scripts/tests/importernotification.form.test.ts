import {
  makeAttr,
  makeFormContext,
  makeExecutionContext,
  makeSection,
  makeTab,
  setupXrm,
} from './xrm-mock.helper';
import {
  showHideCharity,
  showHidePlaceOfOrigin,
  showHideCommoditySections,
  checkForMultipleCommodities,
} from '../src/importernotification.form';

setupXrm();

// ---------------------------------------------------------------------------
// showHideCharity
// ---------------------------------------------------------------------------

describe('showHideCharity', () => {
  const TYPE_CVEDA = 714100000;

  function buildCtx(type: number | null | undefined, importingFromCharity: boolean | null) {
    const charityTab = makeTab();
    const attrs: Record<string, ReturnType<typeof makeAttr>> = {
      defraimp_importingfromcharity: makeAttr(importingFromCharity),
    };
    if (type !== undefined) {
      attrs['defraimp_type'] = makeAttr(type);
    }
    const fc = makeFormContext(attrs, {}, { Charity_Tab: charityTab });
    return { charityTab, fc };
  }

  test('shows Charity_Tab when importingFromCharity is true', () => {
    const { charityTab, fc } = buildCtx(null, true);
    showHideCharity(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(charityTab.setVisible).toHaveBeenCalledWith(true);
  });

  test('hides Charity_Tab when importingFromCharity is false', () => {
    const { charityTab, fc } = buildCtx(null, false);
    showHideCharity(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(charityTab.setVisible).toHaveBeenCalledWith(false);
  });

  test('hides Charity_Tab when importingFromCharity is null (coerces to false)', () => {
    const { charityTab, fc } = buildCtx(null, null);
    showHideCharity(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(charityTab.setVisible).toHaveBeenCalledWith(false);
  });

  test('adds OnSave and OnPostSave handlers when type is CVEDA (714100000)', () => {
    const { fc } = buildCtx(TYPE_CVEDA, false);
    showHideCharity(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(fc.data.entity.addOnSave).toHaveBeenCalledTimes(1);
    expect(fc.data.entity.addOnPostSave).toHaveBeenCalledTimes(1);
  });

  test('does not add OnSave and OnPostSave handlers when type is not CVEDA', () => {
    const { fc } = buildCtx(714100001, false);
    showHideCharity(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(fc.data.entity.addOnSave).not.toHaveBeenCalled();
    expect(fc.data.entity.addOnPostSave).not.toHaveBeenCalled();
  });

  test('does not add handlers when type is null', () => {
    const { fc } = buildCtx(null, false);
    showHideCharity(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(fc.data.entity.addOnSave).not.toHaveBeenCalled();
    expect(fc.data.entity.addOnPostSave).not.toHaveBeenCalled();
  });
});

// ---------------------------------------------------------------------------
// showHidePlaceOfOrigin
// ---------------------------------------------------------------------------

describe('showHidePlaceOfOrigin', () => {
  const TYPE_GBN_AG = 714100005;

  function buildCtx(type: number | null) {
    const placeOfOriginTab = makeTab();
    const fc = makeFormContext(
      { defraimp_type: makeAttr(type) },
      {},
      { placeoforigin_tab: placeOfOriginTab }
    );
    return { placeOfOriginTab, fc };
  }

  test('shows placeoforigin_tab when type is GBN AG (714100005)', () => {
    const { placeOfOriginTab, fc } = buildCtx(TYPE_GBN_AG);
    showHidePlaceOfOrigin(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(placeOfOriginTab.setVisible).toHaveBeenCalledWith(true);
  });

  test('hides placeoforigin_tab when type is not GBN AG', () => {
    const { placeOfOriginTab, fc } = buildCtx(714100000);
    showHidePlaceOfOrigin(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(placeOfOriginTab.setVisible).toHaveBeenCalledWith(false);
  });

  test('hides placeoforigin_tab when type is null', () => {
    const { placeOfOriginTab, fc } = buildCtx(null);
    showHidePlaceOfOrigin(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(placeOfOriginTab.setVisible).toHaveBeenCalledWith(false);
  });
});

// ---------------------------------------------------------------------------
// showHideCommoditySections
// ---------------------------------------------------------------------------

describe('showHideCommoditySections', () => {
  function buildCtx(type: number | null) {
    const addressSection = makeSection();
    const animalSection = makeSection();
    const tab = makeTab({
      commoditycomplements_tab_section_2: addressSection,
      animal_details_commodity_tab_section: animalSection,
    });
    const fc = makeFormContext(
      { defraimp_type: makeAttr(type) },
      {},
      { commoditycomplements_tab: tab }
    );
    return { addressSection, animalSection, fc };
  }

  test('hides address section and shows animal section for GBN-AG', () => {
    const { addressSection, animalSection, fc } = buildCtx(714100005);
    showHideCommoditySections(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(addressSection.setVisible).toHaveBeenCalledWith(false);
    expect(animalSection.setVisible).toHaveBeenCalledWith(true);
  });

  test('shows address section and hides animal section for another type', () => {
    const { addressSection, animalSection, fc } = buildCtx(714100000);
    showHideCommoditySections(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(addressSection.setVisible).toHaveBeenCalledWith(true);
    expect(animalSection.setVisible).toHaveBeenCalledWith(false);
  });

  test('treats an empty type as not GBN-AG', () => {
    const { addressSection, animalSection, fc } = buildCtx(null);
    showHideCommoditySections(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(addressSection.setVisible).toHaveBeenCalledWith(true);
    expect(animalSection.setVisible).toHaveBeenCalledWith(false);
  });
});

// ---------------------------------------------------------------------------
// checkForMultipleCommodities
// ---------------------------------------------------------------------------

describe('checkForMultipleCommodities', () => {
  const caseworkerSection = 'caseworker_intervention_section';

  function buildCtx(hasMultiple: boolean | null, caseworkerIntervened: boolean | null) {
    const section = makeSection();
    const attrs = {
      defraimp_hasmultiplecommoditycodes: makeAttr(hasMultiple),
      defraimp_caseworkerintervention: makeAttr(caseworkerIntervened),
    };
    const fc = makeFormContext(
      attrs,
      {},
      { details_tab: makeTab({ [caseworkerSection]: section }) }
    );
    return { section, fc };
  }

  test('shows caseworker section when hasMultipleCommodities is true', () => {
    const { section, fc } = buildCtx(true, false);
    checkForMultipleCommodities(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(section.setVisible).toHaveBeenCalledWith(true);
  });

  test('shows ERROR notification when multiple commodities and no caseworker intervention', () => {
    const { fc } = buildCtx(true, false);
    checkForMultipleCommodities(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(fc.ui.clearFormNotification).toHaveBeenCalledWith('multipleCommodityNotification');
    expect(fc.ui.setFormNotification).toHaveBeenCalledWith(
      'More than 1 Commodity Code - No caseworker intervention',
      'ERROR',
      'multipleCommodityError'
    );
  });

  test('shows INFO notification when multiple commodities and caseworker has intervened', () => {
    const { fc } = buildCtx(true, true);
    checkForMultipleCommodities(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(fc.ui.clearFormNotification).toHaveBeenCalledWith('multipleCommodityError');
    expect(fc.ui.setFormNotification).toHaveBeenCalledWith(
      'More than 1 Commodity Code - caseworker has intervened',
      'INFO',
      'multipleCommodityNotification'
    );
  });

  test('hides caseworker section when hasMultipleCommodities is false', () => {
    const { section, fc } = buildCtx(false, null);
    checkForMultipleCommodities(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(section.setVisible).toHaveBeenCalledWith(false);
  });

  test('clears both notifications when hasMultipleCommodities is false', () => {
    const { fc } = buildCtx(false, null);
    checkForMultipleCommodities(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(fc.ui.clearFormNotification).toHaveBeenCalledWith('multipleCommodityError');
    expect(fc.ui.clearFormNotification).toHaveBeenCalledWith('multipleCommodityNotification');
    expect(fc.ui.setFormNotification).not.toHaveBeenCalled();
  });

  test('hides caseworker section when hasMultipleCommodities is null', () => {
    const { section, fc } = buildCtx(null, null);
    checkForMultipleCommodities(makeExecutionContext(fc) as unknown as Xrm.Events.EventContext);
    expect(section.setVisible).toHaveBeenCalledWith(false);
  });
});
