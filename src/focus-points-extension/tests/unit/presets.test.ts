import { describe, expect, it } from 'vitest';
import { MAX_DOMAINS_PER_TARGET } from '@/lib/constants';
import { normalizeDomain } from '@/lib/domain/normalize';
import { parseDomainInput, TARGET_PRESETS } from '@/lib/targets/presets';

describe('parseDomainInput', () => {
  it('normalizes, deduplicates and reports rejected parts', () => {
    expect(parseDomainInput('https://www.YouTube.com/watch, youtu.be youtube.com; zla!domena', normalizeDomain)).toEqual({
      accepted: ['youtube.com', 'youtu.be'],
      rejected: ['zla!domena'],
    });
  });

  it('handles empty input', () => {
    expect(parseDomainInput('  ', normalizeDomain)).toEqual({ accepted: [], rejected: [] });
  });
});

describe('TARGET_PRESETS', () => {
  it('contain only valid, normalized domains and package names', () => {
    for (const preset of TARGET_PRESETS) {
      expect(preset.domains.length).toBeLessThanOrEqual(MAX_DOMAINS_PER_TARGET);
      for (const domain of preset.domains) {
        expect(normalizeDomain(domain)).toBe(domain);
      }

      expect(preset.androidPackageName).toMatch(/^[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+$/);
    }
  });
});
