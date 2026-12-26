// Runs before the first paint, so that visitors without a Mac never see a download button.
import { detect } from './platform.js';
document.documentElement.dataset.os = detect({ platform: navigator.platform, userAgent: navigator.userAgent, maxTouchPoints: navigator.maxTouchPoints, uaPlatform: navigator.userAgentData?.platform });
