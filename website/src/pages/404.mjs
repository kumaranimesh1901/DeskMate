import { sprite } from '../layout.mjs';
export const page = { path: '/404.html', title: 'Page not found', description: 'This page does not exist.', noindex: true };
export const body = () => `<section class="closing"><div class="wrap"><h1>Nobody lives here</h1><p class="lead wrap">The page you wanted has moved or never existed.</p><div class="actions"><a class="btn primary" href="/">Go to the home page</a></div>${sprite('nyx', 'look')}</div></section>`;
