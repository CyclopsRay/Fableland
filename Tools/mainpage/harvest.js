// The harvest for the main-page concepts: run in the Tripo Studio page (generate-image) once the
// pictures have finished. Its return value is read by fetch_mainpage.py, which finds the last
// TRIPO_HARVEST_V1 block in the session transcript (the page cannot reach localhost itself).
// As in Tools/protagonist_art/mugshot_harvest.js: every entry had an input picture, so the
// prompt may be any of the entry's buttons, and only the /generate-image/ picture is harvested.
// WANT: [id, the prompt's first words, a phrase only that sheet has]; a re-roll gets its own
// id and the same phrases, and takes the n-th match (newest first) via the 4th field.
(() => {
  const REST = "Title-screen key art for a 2.5D arena fighting game";
  const EDIT = "Edit the attached title-screen illustration";
  const WANT = [
    ["MP-A", REST, "torn into five pieces", 0],
    ["MP-B", REST, "deep black rifts of void", 0],
    ["MP-C", REST, "stolen colour", 0],
    ["MP-H5", EDIT, "its realm gets its colour back", 0],
    ["MP-H6", EDIT, "The VOID king now smiles", 0],
    // round 1b: the bird's-eye view, painted in layers
    ["MP-L1", "Title-screen background for a 2.5D fighting game", "breathtaking bird's-eye view", 0],
    ["MP-L2", "Character art sheet for a storybook fighting game", "NEW, dynamic flying action pose", 0],
    ["MP-D", "Repaint the attached picture as one seamless", "replace the black cone with the VOID king", 0],
    // round 1c: the owner's corrections
    ["MP-L2F", "Edit the attached character sheet", "fix only these drawing mistakes", 0],
    ["MP-D2", "Repaint the attached picture as one seamless", "colossal black typhoon", 0],
    // round 2 (2026-11-30): the main page's two missing layers, the save book
    ["MP-BGC", "Edit the attached painting", "paint them in full, warm, living colours", 0],
    ["MP-VK", "A single character figure", "the shadow king of the void", 0],
    ["MP-VKS", "Edit the attached picture", "Add only a smile", 0],
    ["SB-A", "Concept art for the save screen", "old wooden desk", 0],
    ["SB-B", "Concept art for the save screen", "float in the pale sky", 0],
    ["SB-A-CLEAN", "Edit the attached picture", "the two pages are clean, empty aged paper", 0],
    ["SB-A-DARK", "Edit the attached picture", "the lamp has gone out", 0],
    ["WP-SHEET", "Six separate story pages", "Victorian gothic storybook", 0],
    ["QUILL", "A single feather quill pen", "standing perfectly vertical", 0],
  ];
  const list = Array.from(document.querySelectorAll('div')).find(d => {
    const c = (d.className || '').toString();
    return c.includes('gap-9') && c.includes('overflow-y-auto');      // the column of results
  });
  const entries = Array.from(list.children);
  let kp = '';
  const e = [];
  for (const [id, prefix, marker, nth] of WANT) {
    const hits = [];
    for (const x of entries) {
      for (const b of x.querySelectorAll('button')) {
        const t = b.textContent.trim();
        if (t.startsWith(prefix) && t.includes(marker)) { hits.push([x, t]); break; }
      }
    }
    const hit = hits[nth || 0];
    if (!hit) { e.push({ id, failed: true, m: 'G', i: [], hits: hits.length }); continue; }
    const [en, full] = hit;
    const meta = (en.textContent.match(/(GPT Image[^|·]*|Midjourney[^|·]*)\s*[|·]?\s*(20\d\d\.\d\d\.\d\d)\s+(\d\d:\d\d)/) || []);
    const recs = Array.from(en.querySelectorAll('img')).map(im => im.currentSrc || im.src || '')
      .filter(u => /tripo-data/.test(u) && /\/generate-image\//.test(u)).map(u => {
        const U = new URL(u);
        kp = U.searchParams.get('Key-Pair-Id');
        const pol = JSON.parse(atob(U.searchParams.get('Policy').replace(/-/g, '+').replace(/_/g, '=').replace(/~/g, '/')));
        const epoch = pol.Statement[0].Condition.DateLessThan['AWS:EpochTime'];
        return U.pathname.replace('/generate-image/', '') + '|' + epoch + '|' + U.searchParams.get('Signature');
      });
    e.push({ id, p: '@recipe len=' + full.length, m: 'G', d: (meta[2] || '').replace(/\./g, '-'), t: meta[3] || '', i: recs, hits: hits.length });
  }
  return 'TRIPO_HARVEST_V1' + JSON.stringify({ kp, e });
})()
