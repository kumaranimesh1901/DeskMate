// Runs before the first paint, so that visitors see the download for their own computer at once.
import { audience, detect } from './platform.js';
const root = document.documentElement;
root.dataset.os = detect({ platform: navigator.platform, userAgent: navigator.userAgent, maxTouchPoints: navigator.maxTouchPoints, uaPlatform: navigator.userAgentData?.platform });
root.dataset.show = audience(root.dataset.os);
