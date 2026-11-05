import { useEffect, useState } from 'react';

/** Bieżący czas lokalny odświeżany co sekundę, wyłącznie na stronach UI (nie w Service Workerze). */
export function useNow(): number {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const interval = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(interval);
  }, []);

  return now;
}
