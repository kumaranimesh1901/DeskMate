export const page = { path: '/create/', title: 'Create Your Character', description: 'DeskMate turns a photo into an animated character with the same hair, clothes and colours. Try the character builder in your browser.' };

const opts = (o, sel) => Object.entries(o).map(([v, t]) => `<option value="${v}"${v === sel ? ' selected' : ''}>${t}</option>`).join('');
const hair = { short: 'Short', messy: 'Messy', swept: 'Swept', curly: 'Curly', bob: 'Bob', long: 'Long', ponytail: 'Ponytail', buzz: 'Buzz', bald: 'Bald' };
const outfit = { hoodie: 'Hoodie and trousers', tee: 'T-shirt and trousers', jacket: 'Open jacket', dress: 'Sweater and skirt', shorts: 'T-shirt and shorts' };
const swatch = (n, t, v) => `<label><input type="color" name="${n}" value="${v}">${t}</label>`;
export const body = () => `
<div class="page-head"><div class="wrap"><h1>Create your character</h1><p class="lead">In the app, a photo fills in the look for you. Here you can try the same wardrobe by hand.</p></div></div>
<div class="wrap stack">
<div class="creator">
  <div class="view"><canvas id="look" width="340" height="330" role="img" aria-label="Preview of your character"></canvas><p id="look-status" role="status"></p><noscript><p>The preview needs JavaScript.</p></noscript></div>
  <form id="creator">
    <label>Hairstyle<select name="hairStyle">${opts(hair, 'ponytail')}</select></label>
    <label>Clothes<select name="outfit">${opts(outfit, 'jacket')}</select></label>
    <div class="swatches full">${swatch('skin', 'Skin', '#c98f68')}${swatch('hair', 'Hair', '#5a3524')}${swatch('top', 'Top', '#2fa37c')}${swatch('bottom', 'Bottom', '#333d52')}${swatch('shoes', 'Shoes', '#f0f0f0')}${swatch('accent', 'Details', '#ffd166')}</div>
    <label class="check"><input type="checkbox" name="glasses" checked> Glasses</label>
    <label class="check"><input type="checkbox" name="beard"> Beard</label>
    <label>Animation<select name="clip">${opts({ idle: 'Idle', walk: 'Walk', dance: 'Dance', wave: 'Wave' }, 'wave')}</select></label>
    <div class="full actions"><button type="button" class="btn primary" data-surprise>Surprise me</button><a class="btn" href="/download/">Get the app</a></div>
  </form>
</div>
<div><h2>From photo to desktop</h2>
<ol class="how"><li><h3>Choose a photo</h3><p>JPG, PNG or WEBP. One person with a clearly visible face works best.</p></li>
<li><h3>Check the look</h3><p>DeskMate reads hair, skin and clothing colours. You correct what it got wrong.</p></li>
<li><h3>Watch it move</h3><p>It builds 20 animations. Play them, change the look or generate again.</p></li>
<li><h3>Save</h3><p>Give your character a name. It joins the others on your computer.</p></li></ol></div>
<div class="split top"><div><h2>A cartoon, not a copy</h2><p class="soft">The character gets the person’s colours, hairstyle and type of clothes. It does not copy the face. All its animations come from DeskMate’s own wardrobe, so nothing flickers or changes between them.</p></div>
<div><h2>Your photo stays with you</h2><p class="soft">Photos are read on your own computer, with the face detection that macOS and Windows bring along. Two optional online services can add detail. They are off until you turn them on, and need your own API key. <a href="/docs/#services">How the services work</a></p></div></div>
</div><section class="tight"></section>`;
