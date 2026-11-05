export interface TargetPreset {
  name: string;
  androidPackageName: string;
  domains: string[];
}

/** Cel współdzielony z telefonem: preset blokuje stronę w Chrome i aplikację na Androidzie. */
export const TARGET_PRESETS: TargetPreset[] = [
  { name: 'YouTube', androidPackageName: 'com.google.android.youtube', domains: ['youtube.com', 'youtu.be'] },
  { name: 'X', androidPackageName: 'com.twitter.android', domains: ['x.com', 'twitter.com'] },
  { name: 'Facebook', androidPackageName: 'com.facebook.katana', domains: ['facebook.com', 'fb.com'] },
  { name: 'Instagram', androidPackageName: 'com.instagram.android', domains: ['instagram.com'] },
  { name: 'TikTok', androidPackageName: 'com.zhiliaoapp.musically', domains: ['tiktok.com'] },
  { name: 'Reddit', androidPackageName: 'com.reddit.frontpage', domains: ['reddit.com'] },
];

/** Dzieli wpis z pola domen na poprawne hosty i odrzucone fragmenty. */
export function parseDomainInput(input: string, normalize: (value: string) => string | null) {
  const accepted: string[] = [];
  const rejected: string[] = [];

  for (const part of input.split(/[\s,;]+/).filter(Boolean)) {
    const domain = normalize(part);
    if (!domain) {
      rejected.push(part);
    } else if (!accepted.includes(domain)) {
      accepted.push(domain);
    }
  }

  return { accepted, rejected };
}
