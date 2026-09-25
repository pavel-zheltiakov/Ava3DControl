// The release being prepared right now, shown on the Releases page before the GitHub release
// exists — it is created when the version tag is pushed. An entry whose tag is already on GitHub
// is ignored, so this never duplicates or overrides a published release.
//
// Generated from RELEASE_NOTES.md by tools/release-feed.py. Edit the notes, not this file.
window.LOCAL_RELEASES = [{
  "tag_name": "v12.1.0-preview.15",
  "name": "Ava3DControl 12.1.0-preview.15",
  "published_at": "2026-09-25T00:00:00Z",
  "html_url": "https://github.com/pavel-zheltiakov/Ava3DControl/releases",
  "body": "# Layers over the view, shadows where the camera looks, and preparations that say when they stop\n\nCode built against `12.1.0-preview.14` still compiles.\n\n## Added\n\n- **View:** 2D layers painted over the 3D picture with shader effects, and events when graphics are lost and restored.\n- **Shadows:** surfaces that opt out of shadows, softer edges, and a sun's shadow fitted to the camera's view.\n- **Scene loading:** a limit on preparations that stop progressing, and textures shared across model files.\n- **Diagnostics:** shader compile and upload times per frame, and offscreen renders on the same timeline.\n\n## Fixed\n\n- **Diagnostics:** negative frame times in exported traces, and a new renderer's first uploads left out.\n- **Scene loading:** preparations that never finished once the view stopped drawing or preparing failed.\n- **Capture:** Retina captures shown at twice their size, and a capture refused right after another finished.\n- **Shadows:** jagged or missing shadows on the CPU renderer.\n- **Browser:** capturing room reflections holding the page for minutes.\n- Improved stability; general bug fixes.\n\n## Worth knowing\n\n- Works with every Avalonia 12.1 release, 12.1.0 to 12.1.3.\n- Offscreen preparation now gives up after a minute without progress, not a minute in total.\n- On the CPU renderer, shadow-casting lights cost more than before.\n- After a lost WebGL context the page still needs a reload to show anything; the view now says when.\n\n**This is a beta.** The next preview needs `--prerelease` to install.\n\nHow to use any of it: *Effects that are not in the scene*, *Interior lighting and HDR*, *Making it fast* and *Deploying to the browser*, in the guide.\n\nDocs: https://pavel-zheltiakov.github.io/Ava3DControl/"
}];
