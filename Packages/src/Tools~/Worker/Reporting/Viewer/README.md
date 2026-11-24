# Report viewer

`mutation-test-elements.js` is the browser bundle of
[mutation-testing-elements](https://github.com/stryker-mutator/mutation-testing-elements) 3.9.0, copied unchanged
from its npm package. It is licensed under the Apache License, Version 2.0 (see `LICENSE` in this folder), and bundles
the upstream project's own dependencies, whose notices are in `THIRD-PARTY-NOTICES.txt` in this folder.

The worker embeds this file in its assembly and inlines it into every HTML report, so a report loads no code from
the network and opens offline.

- npm tarball: `https://registry.npmjs.org/mutation-testing-elements/-/mutation-testing-elements-3.9.0.tgz`
- Tarball integrity (the registry's `dist.integrity`):
  `sha512-3G4GhBO8Wc/ZrqOJ5uT8AbM1h/ew9kfX0MIlpy59gWu/amMZyKH3TreKAOMwwXNibhZMOL7A3n5nFvhYWLdtYQ==`
- File in the tarball: `package/dist/mutation-test-elements.js`
- SHA-256 of the file: `751fb010242b0b44e32d84fe7fe0b9ff1da182823b94f59f5c52b001fcfc163b`

## Updating

1. Download the new version's tarball from the npm registry, and check that its SHA-512 matches the `dist.integrity`
   the registry lists for that version.
2. Copy `package/dist/mutation-test-elements.js` and `package/LICENSE` into this folder, unchanged.
3. Find the packages the new bundle contains and their versions again, and rebuild `THIRD-PARTY-NOTICES.txt` from
   their license files, copied from their npm tarballs rather than typed:
   - `package/dist/index.js` in the tarball marks every module it took in with
     `//#region ../../node_modules/.pnpm/<name>@<version>/...`. lit is external in `index.js` but is part of the
     browser bundle `mutation-test-elements.js`.
   - The versions of the lit parts are the values the bundle pushes to `litHtmlVersions`, `reactiveElementVersions`
     and `litElementVersions`.
   - The version of tailwindcss is in the comment at the top of the bundle's CSS.
   - prism-svelte's `Prism.languages.svelte` is joined into the prism part of the bundle; its version is in the
     devDependencies of the upstream `package.json`.
   - The rolldown runtime helpers come from the rolldown version that the upstream build's vite resolved.
4. Update the version, integrity and SHA-256 above, the pinned hash and version in `HtmlReportTests`, and the version
   in `NOTICE`.
5. Run the worker tests. Besides the hash, they check that the bundle contains no `<script` or `</script`, which would
   break the page it is inlined into.
