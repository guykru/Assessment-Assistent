// Anfragen am Fenster vorbei. Das Cookie allein genügt der App nicht, den zweiten Wert kennt nur die Seite, siehe Zugang.cs.
const mit = (page, art) => async (url, angaben = {}) =>
  page.request[art](url, { ...angaben, headers: { ...angaben.headers, 'X-Seite': await page.evaluate(() => localStorage.getItem('seite')) } });

exports.anfragen = page => ({ get: mit(page, 'get'), post: mit(page, 'post'), fetch: mit(page, 'fetch') });
