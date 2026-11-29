// The "harvest": read the signed links of generated images out of Tripo Studio's
// Generate Image page (https://studio.tripo3d.ai/workspace/generate-image), so that
// fetch_tripo_images.py can download them. Run it in the page (the built-in browser's
// javascript tool) after the generations have finished; its return value has to come back
// as the tool's result — a page-side fetch to localhost is blocked.
//
// WANT lists what to collect: [id, the first words of the prompt as typed]. The newest
// generation whose prompt starts with those words is taken. An id is "<SET>-<WORLD>-<NAME>"
// (VKB-VK-GROUND, FOE-VK-CRAB); the file is saved as <id>.png.
//
// Only "@recipe" travels back as the prompt: fetch_tripo_images.py reads the full text from
// the recipe file by id (--recipe). Sending 1,800 characters per sheet through the page and
// back costs context for nothing.
//
// What a record is: "<path under generate-image/>|<expiry, epoch s>|<signature>". Links are
// signed per file and expire within hours: fetch straight after harvesting.
(() => {
  const WANT = [
    ["VKB-VK-GROUND", "Material sheet for the ground of a 2D side-view platform game"],
  ];
  const list = Array.from(document.querySelectorAll('div')).find(d => {
    const c = (d.className || '').toString();
    return c.includes('gap-9') && c.includes('overflow-y-auto');      // the column of results
  });
  const entries = Array.from(list.children);
  let kp = '';
  const e = [];
  for (const [id, prefix] of WANT) {
    // The prompt is one of the entry's buttons - the first one, unless the generation had an
    // input picture: then the first button is that picture's thumbnail and has no text.
    const promptOf = x => Array.from(x.querySelectorAll('button')).find(b => b.textContent.trim().startsWith(prefix));
    const en = entries.find(x => promptOf(x));
    if (!en) { e.push({ id, failed: true, m: 'G', i: [] }); continue; }
    const full = promptOf(en).textContent.trim();
    const meta = (en.textContent.match(/(GPT Image[^|·]*|Midjourney[^|·]*)\s*[|·]?\s*(20\d\d\.\d\d\.\d\d)\s+(\d\d:\d\d)/) || []);
    // Results live under /generate-image/; an input picture (/tripo-studio/.../input.webp) is
    // shown in the same entry and must not be taken for a result.
    const recs = Array.from(en.querySelectorAll('img')).map(im => im.currentSrc || im.src || '')
      .filter(u => /tripo-data/.test(u) && new URL(u).pathname.startsWith('/generate-image/')).map(u => {
        const U = new URL(u);
        kp = U.searchParams.get('Key-Pair-Id');
        const pol = JSON.parse(atob(U.searchParams.get('Policy').replace(/-/g, '+').replace(/_/g, '=').replace(/~/g, '/')));
        const epoch = pol.Statement[0].Condition.DateLessThan['AWS:EpochTime'];
        return U.pathname.replace('/generate-image/', '') + '|' + epoch + '|' + U.searchParams.get('Signature');
      });
    e.push({ id, p: '@recipe len=' + full.length, m: /Midjourney/.test(meta[1] || '') ? 'M' : 'G',
             d: (meta[2] || '').replace(/\./g, '-'), t: meta[3] || '', i: recs });
  }
  return 'TRIPO_HARVEST_V1' + JSON.stringify({ kp, e });
})()
