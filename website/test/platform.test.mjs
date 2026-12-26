import assert from 'node:assert/strict';
import test from 'node:test';
import { audience, detect, macProblem, windowsProblem } from '../src/client/platform.js';

const cases = [
  ['mac', { platform: 'MacIntel', userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Safari', maxTouchPoints: 0 }],
  ['mac', { platform: 'MacIntel', uaPlatform: 'macOS', userAgent: 'Macintosh Chrome' }],
  ['ios', { platform: 'MacIntel', userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Safari', maxTouchPoints: 5 }],
  ['ios', { platform: 'iPhone', userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', maxTouchPoints: 5 }],
  ['android', { platform: 'Linux armv81', userAgent: 'Mozilla/5.0 (Linux; Android 15; Pixel 9)' }],
  ['windows', { platform: 'Win32', userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)' }],
  ['linux', { platform: 'Linux x86_64', userAgent: 'Mozilla/5.0 (X11; Linux x86_64)' }],
];
for (const [os, nav] of cases) test(`${os}: ${nav.userAgent}`, () => assert.equal(detect(nav), os));

test('warns on Intel and on an old macOS, and only then', () => {
  assert.match(macProblem({ architecture: 'x86', platformVersion: '15.0' }, ['arm64'], '14.0'), /Intel/);
  assert.match(macProblem({ architecture: 'arm', platformVersion: '13.6' }, ['arm64'], '14.0'), /macOS 13/);
  assert.equal(macProblem({ architecture: 'arm', platformVersion: '26.1' }, ['arm64'], '14.0'), null);
  assert.equal(macProblem({}, ['arm64'], '14.0'), null);
});

test('warns on a Windows that is too old or 32-bit, and only then', () => {
  assert.match(windowsProblem({ platformVersion: '6.0.0' }), /too old/); assert.match(windowsProblem({ platformVersion: '0.3' }), /too old/);
  assert.match(windowsProblem({ platformVersion: '10.0.0', bitness: '32', wow64: false }), /32-bit/);
  for (const v of [{ platformVersion: '7.0.0', bitness: '64' }, { platformVersion: '19.0.0', bitness: '32', wow64: true }, {}]) assert.equal(windowsProblem(v), null);
});
test('phones and Linux see neither download first', () => assert.deepEqual(['mac', 'windows', 'linux', 'ios', 'android'].map(audience), ['mac', 'windows', 'other', 'other', 'other']));
