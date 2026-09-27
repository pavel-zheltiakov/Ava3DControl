// The release being prepared right now, shown on the Releases page before the GitHub release
// exists — it is created when the version tag is pushed. An entry whose tag is already on GitHub
// is ignored, so this never duplicates or overrides a published release.
//
// Generated from RELEASE_NOTES.md by tools/release-feed.py. Edit the notes, not this file.
window.LOCAL_RELEASES = [{
  "tag_name": "v12.1.0-preview.16",
  "name": "Ava3DControl 12.1.0-preview.16",
  "published_at": "2026-09-27T00:00:00Z",
  "html_url": "https://github.com/pavel-zheltiakov/Ava3DControl/releases",
  "body": "# Physical materials in one line\n\nCode built against `12.1.0-preview.15` still compiles.\n\n## Added\n\n- **Materials:** metal, stone, wood and eight more material classes, each one line with presets and ageing.\n\n## Worth knowing\n\n- Generated materials bake on the GPU, or on the CPU where there is none.\n- On the CPU renderer, generated materials show their maps' average roughness and metalness.\n\n**This is a beta.** The next preview needs `--prerelease` to install.\n\nHow to use it: *Materials from a list*, in the guide.\n\nDocs: https://pavel-zheltiakov.github.io/Ava3DControl/"
}];
