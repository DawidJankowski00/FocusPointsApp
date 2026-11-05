import { browser } from 'wxt/browser';
import { BADGE_ALARM, EXPIRE_ALARM_PREFIX, ensureSyncAlarm, SYNC_ALARM } from '@/lib/blocking/alarms';
import { applyBlockingFromStorage, enforceNavigatedTab } from '@/lib/blocking/applyRules';
import { syncState } from '@/lib/state/sync';

const STATE_KEYS = ['fp:state', 'fp:session'];

async function syncAndApply() {
  await syncState();
  await applyBlockingFromStorage();
}

function logFailure(error: unknown) {
  console.error('FocusPoints: operacja w tle nie powiodła się', error);
}

// Brak stanu w zmiennych globalnych: po uśpieniu wszystko wraca z chrome.storage.
// Wymóg MV3: wszystkie nasłuchy rejestrujemy synchronicznie.
export default defineBackground(() => {
  browser.storage.onChanged.addListener((changes, area) => {
    if (area === 'local' && STATE_KEYS.some((key) => key in changes)) {
      applyBlockingFromStorage().catch(logFailure);
    }
  });

  browser.tabs.onUpdated.addListener((tabId, changeInfo) => {
    if (changeInfo.url) {
      enforceNavigatedTab(tabId, changeInfo.url).catch(logFailure);
    }
  });

  const onBrowserEvent = () => {
    ensureSyncAlarm().then(syncAndApply).catch(logFailure);
  };
  browser.runtime.onInstalled.addListener(onBrowserEvent);
  browser.runtime.onStartup.addListener(onBrowserEvent);

  browser.alarms.onAlarm.addListener((alarm) => {
    if (alarm.name === SYNC_ALARM) {
      syncAndApply().catch(logFailure);
    } else if (alarm.name === BADGE_ALARM || alarm.name.startsWith(EXPIRE_ALARM_PREFIX)) {
      applyBlockingFromStorage().catch(logFailure);
    }
  });
});
