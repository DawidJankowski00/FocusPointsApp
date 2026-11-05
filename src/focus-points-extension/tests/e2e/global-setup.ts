import { API_URL } from './helpers';

export default async function globalSetup() {
  try {
    const response = await fetch(`${API_URL}/health`);
    const health = (await response.json()) as { status: string };
    if (health.status === 'ok') {
      return;
    }
  } catch {
    // Czytelny komunikat poniżej.
  }

  throw new Error(`API nie działa pod ${API_URL}. Uruchom: cd src/FocusPoints.Api; func start (Storage:Provider=InMemory).`);
}
