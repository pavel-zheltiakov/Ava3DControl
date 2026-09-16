// The release being prepared right now, shown on the Releases page before the GitHub release
// exists — it is created when the version tag is pushed. An entry whose tag is already on GitHub
// is ignored, so this never duplicates or overrides a published release.
//
// Generated from RELEASE_NOTES.md by tools/release-feed.py. Edit the notes, not this file.
window.LOCAL_RELEASES = [{
  "tag_name": "v12.1.0-preview.14",
  "name": "Ava3DControl 12.1.0-preview.14",
  "published_at": "2026-09-17T00:00:00Z",
  "html_url": "https://github.com/pavel-zheltiakov/Ava3DControl/releases",
  "body": "# Frames you can ask for, scenes that arrive ready, and models loaded once\n\nCode built against `12.1.0-preview.13` still compiles, unless it used SharpGLTF through this package.\n\n## Added\n\n- **Diagnostics:** frame cost trace, frame capture and rendering without a window.\n- **Scene loading:** reusable models, scene preloading and a GPU memory budget.\n- **Rendering:** levels of detail, draw distance and reflections captured from rooms.\n- **View:** blends into your window while loading, and recovers from graphics loss.\n- **Geometry:** meshes from signed-distance functions.\n\n## Fixed\n\n- **Diagnostics:** captures missing bloom or dropping a second request.\n- **Scene loading:** stalls when switching scenes, and untextured models with external images.\n- **Rendering:** frame-rate cap ignored under overlays, and texture program crashes.\n- **Geometry:** folded groups misplacing children and merging different materials.\n- Improved performance, stability and browser build size; general bug fixes.\n\n## Worth knowing\n\n- The control reads glTF itself; SharpGLTF is no longer needed.\n- Static frame capture is obsolete; capture from the view instead.\n- A new HDR environment keeps the old lighting until ready.\n- Unprepared scenes still show white placeholders until textures load.\n- Rendering without a window on OpenGL awaits Avalonia support.\n- A lost WebGL context requires a page reload.\n\n**This is a beta.** The next preview needs `--prerelease` to install.\n\nHow to use any of it: *How a frame happens*, *Making it fast*, *Interior lighting and HDR*, *Deploying to the browser* and *glTF mapping*, in the guide.\n\nDocs: https://pavel-zheltiakov.github.io/Ava3DControl/"
}];
