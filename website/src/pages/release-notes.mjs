export const page = { path: '/release-notes/', title: 'Release Notes', description: 'What changed in each version of DeskMate for macOS and Windows.' };
export const body = ({ slot }) => `<div class="page-head"><div class="wrap"><h1>Release notes</h1><p class="lead">What changed, version by version.</p></div></div>
<section class="tight"><div class="wrap"><div class="prose solo" data-release="history">${slot('history')}</div></div></section><section class="tight"></section>`;
