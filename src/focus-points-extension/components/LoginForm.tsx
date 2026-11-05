import { useEffect, useState, type FormEvent } from 'react';
import { getHealth } from '@/lib/api/endpoints';
import { loginLocalDev } from '@/lib/auth/localDevLogin';
import { getApiBaseUrl } from '@/lib/config';
import { Button, ErrorBanner, Field, Input } from './ui';

type ApiStatus = 'checking' | 'online' | 'offline';

const STATUS_DOT: Record<ApiStatus, string> = {
  checking: 'bg-slate-500',
  online: 'bg-success',
  offline: 'bg-debt',
};

export function LoginForm() {
  const [email, setEmail] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [apiUrl, setApiUrl] = useState('');
  const [status, setStatus] = useState<ApiStatus>('checking');

  useEffect(() => {
    void getApiBaseUrl()
      .then(setApiUrl)
      .catch(() => setStatus('offline'));
    void getHealth()
      .then(() => setStatus('online'))
      .catch(() => setStatus('offline'));
  }, []);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await loginLocalDev(email);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Logowanie nie powiodło się.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <Field label="Adres e-mail">
        <Input type="email" required autoFocus value={email} placeholder="ty@example.com" onChange={(event) => setEmail(event.target.value)} />
      </Field>
      {error && <ErrorBanner message={error} />}
      <Button type="submit" busy={busy} disabled={!email.trim()} className="w-full">
        Zaloguj
      </Button>
      <p className="flex items-center gap-1.5 text-xs text-slate-400">
        <span className={`h-2 w-2 shrink-0 rounded-full ${STATUS_DOT[status]}`} aria-hidden="true" />
        <span className="truncate">
          API {status === 'online' ? 'działa' : status === 'offline' ? 'niedostępne' : 'sprawdzanie'}: {apiUrl}
        </span>
      </p>
    </form>
  );
}
