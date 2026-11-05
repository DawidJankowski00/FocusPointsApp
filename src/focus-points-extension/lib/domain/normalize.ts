// Lustro TargetValidator.NormalizeDomain z FocusPoints.Shared.
const HOST_PATTERN = /^(?!-)[a-z0-9-]{1,63}(?<!-)(\.(?!-)[a-z0-9-]{1,63}(?<!-))+$/;

/** Sam host: małe litery, bez protokołu, ścieżki, portu i www. Niepoprawne wejście daje null. */
export function normalizeDomain(input: string | null | undefined): string | null {
  let host = input?.trim().toLowerCase() ?? '';

  const scheme = host.indexOf('://');
  if (scheme >= 0) {
    host = host.slice(scheme + 3);
  }

  const end = host.search(/[/?#]/);
  if (end >= 0) {
    host = host.slice(0, end);
  }

  const port = host.indexOf(':');
  if (port >= 0) {
    host = host.slice(0, port);
  }

  host = host.replace(/\.+$/, '');
  if (host.startsWith('www.')) {
    host = host.slice(4);
  }

  return HOST_PATTERN.test(host) ? host : null;
}

/** Dokładne dopasowanie lub subdomena: m.youtube.com pasuje do youtube.com, notyoutube.com nie. */
export function domainMatches(hostname: string, domain: string): boolean {
  const host = hostname.toLowerCase();
  return host === domain || host.endsWith(`.${domain}`);
}
