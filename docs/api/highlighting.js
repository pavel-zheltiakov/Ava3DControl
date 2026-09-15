// Vendored grammars keep highlighting available from file URLs and without a network connection.
(() => {
  if (typeof hljs === 'undefined') return;

  // Keep the generator's exact type links. Matching names after highlighting would also turn unrelated
  // member names, strings and comments into links when they happen to share a type's spelling.
  function captureLinks(code) {
    const links = new Map();
    const walker = document.createTreeWalker(code, NodeFilter.SHOW_TEXT);
    let offset = 0;
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
      const anchor = node.parentElement.closest('a.api-type-link');
      if (anchor && code.contains(anchor)) {
        if (!links.has(anchor)) links.set(anchor, { start: offset, anchor: anchor.cloneNode(false) });
        links.get(anchor).end = offset + node.length;
      }
      offset += node.length;
    }
    return [...links.values()];
  }

  function restoreLinks(code, links) {
    // Work backwards so splitting a syntax span cannot disturb a later link's range.
    for (const { start, end, anchor } of links.reverse()) {
      if (start === end) continue;
      const walker = document.createTreeWalker(code, NodeFilter.SHOW_TEXT);
      const range = document.createRange();
      let offset = 0;
      let started = false;
      for (let node = walker.nextNode(); node; node = walker.nextNode()) {
        const next = offset + node.length;
        if (!started && start < next) {
          range.setStart(node, start - offset);
          started = true;
        }
        if (started && end <= next) {
          range.setEnd(node, end - offset);
          anchor.append(range.extractContents());
          range.insertNode(anchor);
          break;
        }
        offset = next;
      }
    }
  }

  for (const code of document.querySelectorAll('pre code')) {
    if (code.dataset.highlighted || /\b(?:no-highlight|nohighlight)\b/.test(code.className)) continue;

    const text = code.textContent;
    const declared = `${code.className} ${code.parentElement.className}`.match(/\blanguage-([\w-]+)/)?.[1];
    const aliases = { xaml: 'xml', cs: 'csharp', shell: 'bash', sh: 'bash', text: 'plaintext' };
    let language = aliases[declared] || declared;
    if (!language) {
      if (/^\s*<(?:[\w!?]|!--)/.test(text)) language = 'xml';
      else if (/^\s*(?:[A-Z][A-Z0-9_]*=|dotnet\s|export\s|\$\s|#!\/)/.test(text)) language = 'bash';
      else language = 'csharp';
    }
    if (language === 'plaintext' || !hljs.getLanguage(language)) continue;

    // Read the original text, including older hand-colored spans. The highlighter escapes it before
    // adding spans, so XAML remains selectable text and is never interpreted as live HTML.
    const links = captureLinks(code);
    code.innerHTML = hljs.highlight(text, { language, ignoreIllegals: true }).value;
    restoreLinks(code, links);
    code.classList.add('hljs', `language-${language}`);
    code.dataset.highlighted = 'yes';
  }
})();
