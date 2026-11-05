import { browser } from 'wxt/browser';

export type DashboardSection = 'tasks' | 'shop' | 'targets' | 'settings' | 'history';

export function openDashboard(section: DashboardSection = 'tasks') {
  return browser.tabs.create({ url: browser.runtime.getURL(`/dashboard.html#${section}` as '/dashboard.html') });
}
