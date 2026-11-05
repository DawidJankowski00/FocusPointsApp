import { storage } from 'wxt/storage';

const LOCAL_API_BASE_URL = 'http://localhost:7071/api';

/** Adres API nadpisany w Ustawieniach (np. inny port podczas testów). */
export const apiBaseUrlOverride = storage.defineItem<string | null>('local:fp:apiBaseUrl', {
  fallback: null,
});

export async function getApiBaseUrl(): Promise<string> {
  const configured =
    (await apiBaseUrlOverride.getValue()) ??
    import.meta.env.WXT_API_BASE_URL ??
    (import.meta.env.MODE === 'development' ? LOCAL_API_BASE_URL : null);

  if (!configured) {
    throw new Error('Brak adresu API: ustaw WXT_API_BASE_URL (patrz .env.example).');
  }

  return configured.replace(/\/+$/, '');
}
