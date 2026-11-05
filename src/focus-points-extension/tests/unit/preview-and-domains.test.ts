import { describe, expect, it } from 'vitest';
import { domainMatches, normalizeDomain } from '@/lib/domain/normalize';
import { completionBonus, defaultPenalty, timeBasedPoints, unlockCost } from '@/lib/points/preview';

// Te same przypadki co PointsCalculatorTests w FocusPoints.Tests.
describe('points preview mirrors PointsCalculator', () => {
  it.each([
    [5, 3],
    [25, 17],
    [30, 20],
    [125, 83],
    [182, 120],
    [480, 317],
  ])('timeBasedPoints(%i) = %i', (minutes, expected) => {
    expect(timeBasedPoints(minutes)).toBe(expected);
  });

  it.each([
    [0, 0],
    [10, 4],
    [30, 8],
    [40, 10],
  ])('completionBonus(%i) = %i', (sum, expected) => {
    expect(completionBonus(sum)).toBe(expected);
  });

  it.each([
    [1, 1],
    [7, 4],
    [30, 15],
    [500, 200],
  ])('defaultPenalty(%i) = %i', (reward, expected) => {
    expect(defaultPenalty(reward)).toBe(expected);
  });

  it.each([
    [1, 2],
    [15, 30],
    [120, 240],
  ])('unlockCost(%i) = %i', (minutes, expected) => {
    expect(unlockCost(minutes)).toBe(expected);
  });
});

describe('normalizeDomain mirrors TargetValidator', () => {
  it.each([
    ['https://www.YouTube.com/watch?v=1', 'youtube.com'],
    ['HTTP://m.youtube.com:8080/x', 'm.youtube.com'],
    [' x.com ', 'x.com'],
    ['example.com.', 'example.com'],
    ['blocked.localtest.me', 'blocked.localtest.me'],
  ])('%s -> %s', (input, expected) => {
    expect(normalizeDomain(input)).toBe(expected);
  });

  it.each(['', 'localhost', 'nie domena.com', '-zla.com', 'a@b.com', null])('rejects %s', (input) => {
    expect(normalizeDomain(input)).toBeNull();
  });
});

describe('domainMatches', () => {
  it('matches the exact domain and subdomains', () => {
    expect(domainMatches('youtube.com', 'youtube.com')).toBe(true);
    expect(domainMatches('m.youtube.com', 'youtube.com')).toBe(true);
    expect(domainMatches('WWW.YouTube.com', 'youtube.com')).toBe(true);
  });

  it('rejects false matches', () => {
    expect(domainMatches('notyoutube.com', 'youtube.com')).toBe(false);
    expect(domainMatches('youtube.com.evil.net', 'youtube.com')).toBe(false);
  });
});
