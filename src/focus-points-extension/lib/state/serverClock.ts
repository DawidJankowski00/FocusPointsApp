/** Różnica zegara serwera i komputera w chwili pobrania stanu. */
export function computeClockOffsetMs(serverUtcNow: string, localNowMs = Date.now()): number {
  return Date.parse(serverUtcNow) - localNowMs;
}

/** Wszystkie decyzje o wygaśnięciu używają czasu serwera, nie zegara systemowego. */
export function serverNow(clockOffsetMs: number, localNowMs = Date.now()): number {
  return localNowMs + clockOffsetMs;
}
