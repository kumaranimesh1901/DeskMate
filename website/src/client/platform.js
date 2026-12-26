// What kind of computer is this? Pure, so it can be tested without a browser.
export function detect({ platform = '', userAgent = '', maxTouchPoints = 0, uaPlatform = '' }) {
  const p = `${uaPlatform} ${platform}`;
  if (/android/i.test(userAgent) || /android/i.test(p)) return 'android';
  if (/iphone|ipad|ipod/i.test(userAgent) || /iphone|ipad|ipod/i.test(p)) return 'ios';
  // iPads ask for desktop pages and call themselves a Mac. No Mac has a touch screen.
  if (/mac/i.test(p) || /macintosh/i.test(userAgent)) return maxTouchPoints > 1 ? 'ios' : 'mac';
  if (/win/i.test(p) || /windows/i.test(userAgent)) return 'windows';
  return 'linux';
}

/** Browsers other than Chrome and Edge do not say which chip or macOS version a Mac has. Then this returns null. */
export function macProblem({ architecture, platformVersion }, archs, minimum) {
  if (architecture === 'x86' && !archs.includes('x86_64')) return 'This looks like a Mac with an Intel chip. DeskMate needs Apple Silicon (M1 or newer) and will not open on it.';
  const have = parseInt(platformVersion, 10), need = parseInt(minimum, 10);
  if (have && need && have < need) return `This Mac seems to run macOS ${have}. DeskMate needs macOS ${need} or later.`;
  return null;
}

/** Chrome and Edge report Windows by its API version: 7 is Windows 10 version 1809, 13 and up is Windows 11. */
export function windowsProblem({ platformVersion, bitness, wow64 }) {
  const have = parseInt(platformVersion, 10);
  if (have >= 0 && have < 7) return 'This version of Windows is too old. DeskMate needs Windows 10 version 1809 or later.';
  if (bitness === '32' && !wow64) return 'This looks like a 32-bit Windows. DeskMate needs a 64-bit Windows and will not run on it.';
  return null;
}

/** Whose parts of the page are shown first. */
export const audience = (os) => (os === 'mac' || os === 'windows' ? os : 'other');
