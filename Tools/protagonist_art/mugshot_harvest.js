// The harvest for a mugshot sheet: tripo_harvest.js (Tools/style_exploration) for a generation
// that had an input image. Run it in the Tripo Studio page after the sheet has finished; its
// return value goes to fetch_tripo_images.py (--set mugshots --recipe mugshot_prompts.json).
//
// Two things differ from a text-only generation (2026-11-29):
//  - the entry's first button is the input picture's thumbnail, not the prompt: look at every
//    button for the prompt;
//  - the entry holds two pictures, the input (…/tripo-studio/…) and the result
//    (…/generate-image/…): only the second is harvested.
// Every mugshot prompt opens with the same words, so WANT also names a phrase from the
// fighter's own sentence: [id, the prompt's first words, a phrase only this sheet has].
(() => {
  const P = "Expression sheet for a video game's health portrait";
  const WANT = [
    ["MUG-POME-A", P, "The character: Pomegraknight"],
    ["MUG-PUMP-A", P, "The character: PumpKing"],
    ["MUG-PIXO-A", P, "The character: Pixolotl"],
    ["MUG-CLEO-A", P, "The character: Cleopastar"],
    ["MUG-SIFU-A", P, "The character: Sifu Pangda"],
  ];
  const list = Array.from(document.querySelectorAll('div')).find(d => {
    const c = (d.className || '').toString();
    return c.includes('gap-9') && c.includes('overflow-y-auto');      // the column of results
  });
  const entries = Array.from(list.children);
  let kp = '';
  const e = [];
  for (const [id, prefix, marker] of WANT) {
    let full = '';
    const en = entries.find(x => Array.from(x.querySelectorAll('button')).some(b => {
      const t = b.textContent.trim();
      if (t.startsWith(prefix) && t.includes(marker)) { full = t; return true; }
      return false;
    }));
    if (!en) { e.push({ id, failed: true, m: 'G', i: [] }); continue; }
    const meta = (en.textContent.match(/(GPT Image[^|·]*|Midjourney[^|·]*)\s*[|·]?\s*(20\d\d\.\d\d\.\d\d)\s+(\d\d:\d\d)/) || []);
    const recs = Array.from(en.querySelectorAll('img')).map(im => im.currentSrc || im.src || '')
      .filter(u => /tripo-data/.test(u) && /\/generate-image\//.test(u)).map(u => {
        const U = new URL(u);
        kp = U.searchParams.get('Key-Pair-Id');
        const pol = JSON.parse(atob(U.searchParams.get('Policy').replace(/-/g, '+').replace(/_/g, '=').replace(/~/g, '/')));
        const epoch = pol.Statement[0].Condition.DateLessThan['AWS:EpochTime'];
        return U.pathname.replace('/generate-image/', '') + '|' + epoch + '|' + U.searchParams.get('Signature');
      });
    e.push({ id, p: '@recipe len=' + full.length, m: 'G', d: (meta[2] || '').replace(/\./g, '-'), t: meta[3] || '', i: recs });
  }
  return 'TRIPO_HARVEST_V1' + JSON.stringify({ kp, e });
})()
