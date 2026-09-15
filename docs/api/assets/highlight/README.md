# highlight.js 11.12.0

Unmodified browser assets from the official release:

- https://github.com/highlightjs/cdn-release/blob/11.12.0/build/highlight.min.js
- https://github.com/highlightjs/cdn-release/blob/11.12.0/build/languages/glsl.min.js
- https://github.com/highlightjs/highlight.js/blob/11.12.0/LICENSE

The common bundle includes C#, XML/XAML and Bash. The additional GLSL grammar handles standalone shader
examples. These files are copied into the generated site so highlighting works offline, including when
opening an HTML file directly. `highlighting.js` selects the grammar; the theme lives in `SiteWriter.cs`.

License: BSD-3-Clause. The complete license is included in `LICENSE` beside the scripts.
