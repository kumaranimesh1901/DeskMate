export const page = { path: '/privacy/', title: 'Privacy Policy', description: 'What DeskMate and this website do with your data. The app collects nothing, and the website has no tracking.' };
export const body = ({ site }) => `<div class="page-head"><div class="wrap"><h1>Privacy Policy</h1><p class="lead">The app collects nothing about you. This website has no tracking, ads or cookies.</p></div></div>
<section class="tight"><div class="wrap"><div class="prose solo"><p>Last updated: ${site.privacyDate}</p>
<h2>The DeskMate app</h2>
<p><strong>No data collection.</strong> The app has no account, analytics or advertising. It does not contact this website, and it does not report what you do.</p>
<p><strong>On your Mac.</strong> Your settings and the characters you make are stored in <code>~/Library/Application Support/DeskMate</code>. API keys, if you add any, are stored in your Keychain. DeskMate reads the position and size of windows so that characters can move around them. It does not read their titles or contents.</p>
<p><strong>Photos.</strong> When you make a character, the photo is read on your Mac. It is not uploaded unless you turn on an optional service.</p>
<h2>Optional AI services</h2>
<p>Two services are off by default. If you turn one on and add your own API key, the app sends the photo you choose directly to that provider: Anthropic for reading the photo, and OpenAI or the address you enter for painting a portrait. Your agreement with that provider then applies: <a href="https://www.anthropic.com/legal/privacy" rel="noopener">Anthropic</a>, <a href="https://openai.com/policies/privacy-policy/" rel="noopener">OpenAI</a>.</p>
<h2>This website</h2>
<p><strong>No tracking.</strong> The website sets no cookies and uses no analytics. The character builder runs in your browser and sends nothing.</p>
<p><strong>Cloudflare</strong> hosts the website. To deliver and protect it, Cloudflare processes technical data such as your IP address and browser type. See the <a href="https://www.cloudflare.com/privacypolicy/" rel="noopener">Cloudflare privacy policy</a>.</p>
<p><strong>GitHub</strong> hosts the downloads. The home and download pages ask GitHub for the latest version, and downloads come from GitHub, so GitHub receives your IP address and browser type. GitHub counts downloads as a total, which this website shows. See the <a href="https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement" rel="noopener">GitHub privacy statement</a>.</p>
<p>Your browser keeps the version information for the current visit, so that it doesn’t have to ask again on each page. It is deleted when you close the tab.</p>
<h2>Children</h2><p>DeskMate does not knowingly collect data from anyone, including children.</p>
<h2>Changes and contact</h2><p>If this policy changes, the new version is published here with a new date.${site.repo ? ` Questions can be asked on <a href="https://github.com/${site.repo}/issues" rel="noopener">GitHub</a>. Posts there are public, so do not include private details.` : ''}</p>
</div></div></section><section class="tight"></section>`;
